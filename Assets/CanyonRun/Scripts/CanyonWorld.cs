using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace CanyonRun
{
    // 峡谷の地形（ファセット調ローポリメッシュ）とゲートを生成する
    //  - タイムアタック：起動時にコース全体を一度に作る
    //  - エンドレス：機体のまわりだけチャンク単位で少しずつ作り、遠く離れたチャンクは捨てる
    public class CanyonWorld : MonoBehaviour
    {
        [Header("Course")]
        public int seed = 7;
        public float length = 9000f;
        public float mouthS = 1000f;
        public float gateSpacing = 380f;
        public float radarCeiling = 220f;

        [Header("Terrain mesh")]
        public float cellSize = 28f;
        public float margin = 2600f;
        public int chunkCells = 48;
        public Material rockMaterial;

        [Header("Endless streaming")]
        public int streamChunkCells = 32;
        public float streamRadius = 4600f;      // この距離までの地形を用意する
        public float streamFogStart = 600f;     // 地形の端が見えないよう霧を手前に寄せる
        public float streamFogEnd = 4200f;
        public float buildBudgetMs = 4f;        // 1フレームあたりの地形生成の時間上限

        [Header("Gates")]
        public Material gateMaterial;
        public float gateRadius = 24f;
        public float targetRadius = 30f;

        // エンドレスで生成の中心にする対象（機体）
        public Transform focus;

        public GameMode Mode { get; private set; }
        public CanyonPath Path { get; private set; }
        public readonly List<GateRing> Gates = new();
        public Vector3 StartPosition { get; private set; }
        public Quaternion StartRotation { get; private set; }
        public float ClearAltitude { get; private set; }
        public float MaxHeight { get; private set; } = 1000f;

        Material rockMat, gateMat;
        Mesh torus;
        Transform terrainRoot, gateRoot;
        readonly List<Mesh> ownedMeshes = new();
        float origFogStart, origFogEnd;

        // エンドレス用
        class Chunk { public GameObject go; public Mesh mesh; }
        class Pending { public Vector2Int key; public float[] heights; public int row; }
        readonly Dictionary<Vector2Int, Chunk> chunks = new();
        readonly List<Vector2Int> scratchKeys = new();
        Pending pending;
        float nextGateS;
        int gateIndex;
        readonly Stopwatch watch = new();

        void Awake()
        {
            origFogStart = RenderSettings.fogStartDistance;
            origFogEnd = RenderSettings.fogEndDistance;
            Build(GameManager.SavedMode);
        }

        void OnDestroy()
        {
            RenderSettings.fogStartDistance = origFogStart;
            RenderSettings.fogEndDistance = origFogEnd;
        }

        // ---------- 構築 ----------
        public void Build(GameMode mode)
        {
            Clear();
            EnsureShared();
            Mode = mode;
            bool endless = mode == GameMode.Endless;
            Path = new CanyonPath(seed, length, mouthS, endless);

            Vector3 p = Path.Sample(0f, out var tan);
            StartPosition = new Vector3(p.x, 110f, p.z);
            StartRotation = Quaternion.LookRotation(tan, Vector3.up);

            terrainRoot = new GameObject("Terrain").transform;
            terrainRoot.SetParent(transform, false);
            gateRoot = new GameObject("Gates").transform;
            gateRoot.SetParent(transform, false);

            if (!endless)
            {
                RenderSettings.fogStartDistance = origFogStart;
                RenderSettings.fogEndDistance = origFogEnd;
                BuildTerrain();
                BuildGates();

                // 終点の先の尾根を越える高度
                Vector3 end = Path.Sample(Path.Length, out var endTan);
                float maxH = 0f;
                for (float f = 0f; f <= 700f; f += 25f)
                    for (float l = -250f; l <= 250f; l += 25f)
                    {
                        Vector3 q = end + endTan * f + Vector3.Cross(Vector3.up, endTan) * l;
                        maxH = Mathf.Max(maxH, Path.Height(q.x, q.z));
                    }
                ClearAltitude = maxH + 30f;
            }
            else
            {
                RenderSettings.fogStartDistance = streamFogStart;
                RenderSettings.fogEndDistance = streamFogEnd;
                ClearAltitude = float.MaxValue;
                MaxHeight = 700f;
                nextGateS = mouthS + 250f;
                gateIndex = 0;
                PrepareStart();
            }
        }

        // スタート地点のまわりの地形を今すぐ用意する（エンドレスのリトライ時など）
        public void PrepareStart()
        {
            if (Mode != GameMode.Endless) return;
            Stream(StartPosition, StartRotation * Vector3.forward, streamRadius);
        }

        void Clear()
        {
            pending = null;
            chunks.Clear();
            Gates.Clear();
            if (terrainRoot != null) Destroy(terrainRoot.gameObject);
            if (gateRoot != null) Destroy(gateRoot.gameObject);
            foreach (var m in ownedMeshes) if (m != null) Destroy(m);
            ownedMeshes.Clear();
        }

        void EnsureShared()
        {
            if (rockMat == null)
            {
                var tex = BuildStrataTexture();
                rockMat = rockMaterial != null ? new Material(rockMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                rockMat.name = "CanyonRock (runtime)";
                rockMat.SetTexture("_BaseMap", tex);
                rockMat.SetColor("_BaseColor", Color.white);
                rockMat.SetFloat("_Smoothness", 0.06f);
            }
            if (gateMat == null)
            {
                // 発光を確実に有効化（インポート時にキーワードが外れることがある）
                gateMat = gateMaterial != null ? new Material(gateMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                gateMat.EnableKeyword("_EMISSION");
                gateMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (torus == null) torus = BuildTorus(1f, 0.075f, 48, 10);
        }

        // ---------- 地形（タイムアタック：一括生成） ----------
        void BuildTerrain()
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in Path.Points)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
            minX -= margin; maxX += margin; minZ -= margin; maxZ += margin;

            int nx = Mathf.CeilToInt((maxX - minX) / cellSize);
            int nz = Mathf.CeilToInt((maxZ - minZ) / cellSize);
            var heights = new float[(nx + 1) * (nz + 1)];
            float hMax = 0f;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    // 格子をわずかに揺らしてローポリ感を出す（決定論的）
                    float jx = (Hash(i, j) - 0.5f) * cellSize * 0.35f;
                    float jz = (Hash(j + 911, i) - 0.5f) * cellSize * 0.35f;
                    float h = Path.Height(minX + i * cellSize + jx, minZ + j * cellSize + jz);
                    heights[j * (nx + 1) + i] = h;
                    hMax = Mathf.Max(hMax, h);
                }
            MaxHeight = hMax;

            for (int cj = 0; cj < nz; cj += chunkCells)
                for (int ci = 0; ci < nx; ci += chunkCells)
                {
                    var mesh = BuildChunk(heights, nx + 1, minX, minZ, ci, cj,
                        Mathf.Min(chunkCells, nx - ci), Mathf.Min(chunkCells, nz - cj), 0, 0);
                    MakeChunkObject($"Chunk_{ci}_{cj}", mesh);
                }
        }

        GameObject MakeChunkObject(string name, Mesh mesh)
        {
            ownedMeshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(terrainRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rockMat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            return go;
        }

        // heights は stride 幅の格子。(gi0, gj0) は格子の揺らぎを決める全体での番号のずれ（チャンク境界で継ぎ目が出ないように）
        Mesh BuildChunk(float[] heights, int stride, float minX, float minZ, int ci, int cj, int cw, int ch, int gi0, int gj0)
        {
            int triCount = cw * ch * 2;
            var verts = new Vector3[triCount * 3];
            var norms = new Vector3[triCount * 3];
            var uvs = new Vector2[triCount * 3];
            var idx = new int[triCount * 3];
            int v = 0;

            Vector3 P(int i, int j)
            {
                float jx = (Hash(i + gi0, j + gj0) - 0.5f) * cellSize * 0.35f;
                float jz = (Hash(j + gj0 + 911, i + gi0) - 0.5f) * cellSize * 0.35f;
                return new Vector3(minX + i * cellSize + jx, heights[j * stride + i], minZ + j * cellSize + jz);
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c, int i, int j)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                float hy = (a.y + b.y + c.y) / 3f;
                float u = Mathf.Clamp01(hy / 900f + (Hash((i + gi0) * 3 + v, j + gj0) - 0.5f) * 0.018f);
                // 平らな面は上面色（下段）、急斜面は地層色（上段）
                float vv = n.y > 0.86f ? 0.25f : 0.75f;
                var uv = new Vector2(u, vv);
                verts[v] = a; verts[v + 1] = b; verts[v + 2] = c;
                norms[v] = norms[v + 1] = norms[v + 2] = n;
                uvs[v] = uvs[v + 1] = uvs[v + 2] = uv;
                idx[v] = v; idx[v + 1] = v + 1; idx[v + 2] = v + 2;
                v += 3;
            }

            for (int j = cj; j < cj + ch; j++)
                for (int i = ci; i < ci + cw; i++)
                {
                    Vector3 a = P(i, j), b = P(i + 1, j), c = P(i, j + 1), d = P(i + 1, j + 1);
                    if (((i + gi0 + j + gj0) & 1) == 0) { Tri(a, c, d, i, j); Tri(a, d, b, i, j); }
                    else { Tri(a, c, b, i, j); Tri(b, c, d, i, j); }
                }

            var mesh = new Mesh { name = $"CanyonChunk_{ci + gi0}_{cj + gj0}" };
            mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = idx;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- 地形（エンドレス：ストリーミング） ----------
        void Update()
        {
            if (Mode != GameMode.Endless || focus == null || Path == null) return;
            Stream(focus.position, focus.forward, 0f);
        }

        float ChunkSize => streamChunkCells * cellSize;

        // チャンクの矩形から点までの水平距離
        float RectDistance(Vector2Int key, Vector3 p)
        {
            float cs = ChunkSize;
            float x0 = key.x * cs, z0 = key.y * cs;
            float dx = Mathf.Max(x0 - p.x, 0f, p.x - (x0 + cs));
            float dz = Mathf.Max(z0 - p.z, 0f, p.z - (z0 + cs));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // syncRadius > 0 のとき、その半径内のチャンクは時間制限なしで今すぐ作る
        void Stream(Vector3 p, Vector3 fwd, float syncRadius)
        {
            float cs = ChunkSize;
            Path.ExtendToZ(p.z + streamRadius + margin + cs);
            ExtendGates();

            // 遠くなったチャンクを捨てる
            scratchKeys.Clear();
            foreach (var kv in chunks)
                if (RectDistance(kv.Key, p) > streamRadius + cs * 0.75f) scratchKeys.Add(kv.Key);
            foreach (var k in scratchKeys)
            {
                var c = chunks[k];
                Destroy(c.go);
                ownedMeshes.Remove(c.mesh);
                Destroy(c.mesh);
                chunks.Remove(k);
            }

            // 機体のすぐ近くは必ず今すぐ作る（生成が追いつかず地形が無い、を防ぐ）
            float urgent = Mathf.Max(syncRadius, 700f);
            Vector3 flatFwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
            flatFwd = flatFwd.sqrMagnitude > 0.01f ? flatFwd.normalized : Vector3.forward;
            Vector3 ahead = p + flatFwd * 900f;

            watch.Restart();
            while (true)
            {
                if (pending == null)
                {
                    pending = PickMissing(p, ahead, out float dist);
                    if (pending == null) break;
                    if (dist > urgent && watch.Elapsed.TotalMilliseconds >= buildBudgetMs) break;
                }
                bool must = RectDistance(pending.key, p) <= urgent;
                if (!AdvancePending(must)) break;   // 時間切れ（続きは次のフレーム）
                if (!must && watch.Elapsed.TotalMilliseconds >= buildBudgetMs) break;
            }
        }

        Pending PickMissing(Vector3 p, Vector3 ahead, out float distToFocus)
        {
            float cs = ChunkSize;
            int x0 = Mathf.FloorToInt((p.x - streamRadius) / cs), x1 = Mathf.FloorToInt((p.x + streamRadius) / cs);
            int z0 = Mathf.FloorToInt((p.z - streamRadius) / cs), z1 = Mathf.FloorToInt((p.z + streamRadius) / cs);
            float bestScore = float.MaxValue; Vector2Int bestKey = default; bool found = false;
            distToFocus = 0f;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var key = new Vector2Int(x, z);
                    if (chunks.ContainsKey(key)) continue;
                    float d = RectDistance(key, p);
                    if (d > streamRadius) continue;
                    // 近いもの、そして進行方向にあるものを優先
                    float score = Mathf.Min(d, RectDistance(key, ahead));
                    if (score < bestScore) { bestScore = score; bestKey = key; found = true; distToFocus = d; }
                }
            if (!found) return null;
            int n = streamChunkCells + 1;
            return new Pending { key = bestKey, heights = new float[n * n], row = 0 };
        }

        // 高さを行ごとに計算する。完成したら true、時間切れなら false
        bool AdvancePending(bool ignoreBudget)
        {
            var pd = pending;
            int n = streamChunkCells + 1;
            int gi0 = pd.key.x * streamChunkCells, gj0 = pd.key.y * streamChunkCells;
            while (pd.row < n)
            {
                int j = pd.row;
                for (int i = 0; i < n; i++)
                {
                    int gi = gi0 + i, gj = gj0 + j;
                    float jx = (Hash(gi, gj) - 0.5f) * cellSize * 0.35f;
                    float jz = (Hash(gj + 911, gi) - 0.5f) * cellSize * 0.35f;
                    pd.heights[j * n + i] = Path.Height(gi * cellSize + jx, gj * cellSize + jz);
                }
                pd.row++;
                if (!ignoreBudget && pd.row < n && watch.Elapsed.TotalMilliseconds >= buildBudgetMs) return false;
            }

            float cs = ChunkSize;
            var mesh = BuildChunk(pd.heights, n, pd.key.x * cs, pd.key.y * cs, 0, 0, streamChunkCells, streamChunkCells, gi0, gj0);
            var go = MakeChunkObject($"Chunk_{pd.key.x}_{pd.key.y}", mesh);
            chunks[pd.key] = new Chunk { go = go, mesh = mesh };
            pending = null;
            return true;
        }

        void ExtendGates()
        {
            while (nextGateS < Path.Length - 1500f)
            {
                Gates.Add(CreateCourseGate(nextGateS, gateIndex));
                gateIndex++;
                nextGateS += gateSpacing;
            }
        }

        static Texture2D BuildStrataTexture()
        {
            const int W = 256;
            var tex = new Texture2D(W, 2, TextureFormat.RGBA32, false, false)
            {
                name = "Strata (runtime)", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            // 行0 = 平らな面, 行1 = 急斜面（地層）  横軸 = 高さ 0..900m
            Color[] steep = { Palette.Sand, Palette.StrataLight, Palette.StrataMid, Palette.StrataLight, Palette.StrataDark,
                              Palette.StrataMid, Palette.StrataLight, Palette.StrataDark, Palette.StrataMid, Palette.SandPale };
            for (int x = 0; x < W; x++)
            {
                float h = x / (W - 1f) * 900f;
                // 地層：高さで段々に色が変わる
                float band = h < 55f ? 0f : 1f + (h - 55f) / 48f;
                int bi = Mathf.Clamp((int)band, 0, steep.Length - 1);
                int bj = Mathf.Clamp(bi + 1, 0, steep.Length - 1);
                float bt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((band - Mathf.Floor(band) - 0.8f) / 0.2f));
                Color s = Color.Lerp(steep[bi], steep[bj], bt);
                s = Color.Lerp(s, Palette.RockShadow, h < 55f ? 0f : 0.08f);

                Color f = h < 70f ? Color.Lerp(Palette.Sand, Palette.Scrub, Mathf.PerlinNoise(x * 0.3f, 0.5f) * 0.35f)
                                  : Color.Lerp(Palette.SandPale, Palette.Scrub, 0.25f);
                tex.SetPixel(x, 0, f);
                tex.SetPixel(x, 1, s);
            }
            tex.Apply(false, true);
            return tex;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        // ---------- ゲート ----------
        void BuildGates()
        {
            int i = 0;
            for (float s = mouthS + 250f; s < length - 1050f; s += gateSpacing, i++)
                Gates.Add(CreateCourseGate(s, i));
            {
                float s = length - 800f;
                Vector3 c = Path.Sample(s, out var tan);
                c.y = Path.FloorAtXZ(s, c.x, c.z) + 50f;
                Gates.Add(CreateGate(c, tan, targetRadius, true, i));
            }
        }

        GateRing CreateCourseGate(float s, int i)
        {
            Vector3 c = Path.Sample(s, out var tan);
            float w = Path.HalfWidthAt(s);
            Vector3 side = Vector3.Cross(Vector3.up, tan);
            c += side * (Mathf.Sin(i * 2.3f) * w * 0.3f);
            c.y = Path.FloorAtXZ(s, c.x, c.z) + 40f + 35f * (0.5f + 0.5f * Mathf.Sin(i * 1.7f));
            return CreateGate(c, tan, gateRadius, false, i);
        }

        GateRing CreateGate(Vector3 pos, Vector3 fwd, float radius, bool isTarget, int index)
        {
            var go = new GameObject(isTarget ? "Gate_TARGET" : $"Gate_{index:00}");
            go.transform.SetParent(gateRoot, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
            var vis = new GameObject("Ring");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = Vector3.one * radius;
            vis.AddComponent<MeshFilter>().sharedMesh = torus;
            var mr = vis.AddComponent<MeshRenderer>();
            mr.sharedMaterial = gateMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var g = go.AddComponent<GateRing>();
            g.Init(radius, isTarget, mr);
            return g;
        }

        // XY平面のトーラス（+Zが通過方向）
        static Mesh BuildTorus(float R, float r, int seg, int side)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 dir = new(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= side; j++)
                {
                    float b = j / (float)side * Mathf.PI * 2f;
                    Vector3 n = dir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(dir * R + n * r);
                    norms.Add(n);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a = i * (side + 1) + j, b = a + side + 1;
                    tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
                }
            var m = new Mesh { name = "GateTorus" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
