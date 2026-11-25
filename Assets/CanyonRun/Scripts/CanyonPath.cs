using System.Collections.Generic;
using UnityEngine;

namespace CanyonRun
{
    // 峡谷の中心線と地形の高さ関数（純粋な計算。生成・ゲート配置・AIが共有）
    // Endless = true のときは終点の尾根を作らず、Extend で中心線をどこまでも伸ばせる
    public class CanyonPath
    {
        public const float Step = 50f;

        public readonly List<Vector3> Points = new();   // y = 谷底の高さ
        public float Length { get; private set; }
        public readonly float MouthS;                   // 峡谷の入口（それ以前は開けた砂漠）
        public readonly bool Endless;

        // 無限モード：この距離から谷が狭まり始め、NarrowEndS で最も狭くなる
        public const float NarrowStartS = 9000f;
        public const float NarrowEndS = 45000f;
        public const float NarrowMin = 0.7f;

        readonly float p1, p2, p3, p4, p5, o1, o2;
        Vector2 headPos;    // 次に追加する点の位置（XZ）
        float headS;        // 次に追加する点の距離

        public CanyonPath(int seed, float length, float mouthS, bool endless = false)
        {
            MouthS = mouthS;
            Endless = endless;
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble() * 100f;
            p1 = R(); p2 = R(); p3 = R(); p4 = R(); p5 = R(); o1 = R() * 37f; o2 = R() * 53f;
            Extend(length);
        }

        // 中心線を少なくとも length まで伸ばす
        public void Extend(float length)
        {
            while (headS <= length + 0.01f)
            {
                Points.Add(new Vector3(headPos.x, FloorAt(headS), headPos.y));
                float h = HeadingAt(headS);
                headPos += new Vector2(Mathf.Sin(h), Mathf.Cos(h)) * Step;
                headS += Step;
            }
            Length = (Points.Count - 1) * Step;
        }

        // 中心線の最後の点の Z が z 以上になるまで伸ばす（進行方向は常に +Z 寄り）
        public void ExtendToZ(float z)
        {
            while (Points[Points.Count - 1].z < z) Extend(Length + Step * 20f);
        }

        float HeadingAt(float s)
        {
            // |角度| <= 1.42rad なので Z は常に増加する（Nearest の高速化はこれを前提にしている）
            float bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MouthS - 300f, MouthS + 700f, s));
            return bend * (0.70f * Mathf.Sin(s / 520f + p1)
                         + 0.50f * Mathf.Sin(s / 240f + p2)
                         + 0.22f * Mathf.Sin(s / 115f + p3));
        }

        public float FloorAt(float s)
        {
            return 34f + 12f * Mathf.Sin(s / 430f + p4) + 7f * Mathf.Sin(s / 170f + p5);
        }

        // 終点からの水平距離で 0..1（最寄り点の切り替わりで不連続にならないよう空間で決める）
        public float EndFactor(float x, float z)
        {
            if (Endless) return 0f;
            Vector3 e = Points[Points.Count - 1];
            float d = Mathf.Sqrt((x - e.x) * (x - e.x) + (z - e.z) * (z - e.z));
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2400f, 200f, d));
        }

        public float FloorAtXZ(float s, float x, float z) => FloorAt(s) + 55f * EndFactor(x, z);

        public float HalfWidthAt(float s)
        {
            float w = 92f + 30f * Mathf.Sin(s / 520f + p3) + 10f * Mathf.Sin(s / 200f + p1);
            if (Endless) w *= Mathf.Lerp(1f, NarrowMin, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NarrowStartS, NarrowEndS, s)));
            float open = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MouthS - 500f, MouthS + 150f, s));
            return Mathf.Lerp(w, 420f, open);
        }

        // 中心線上の位置と進行方向
        public Vector3 Sample(float s, out Vector3 tangent)
        {
            s = Mathf.Clamp(s, 0f, Length);
            float f = s / Step;
            int i = Mathf.Min((int)f, Points.Count - 2);
            float t = f - i;
            Vector3 a = Points[i], b = Points[i + 1];
            tangent = (b - a); tangent.y = 0f; tangent.Normalize();
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y = FloorAt(s);
            return p;
        }

        // 最寄りの中心線への水平距離と、その地点の距離パラメータ s
        // 点の Z は単調増加なので、Z で二分探索してから前後に広げ、Z 差だけで見込みのない区間は打ち切る
        public void Nearest(float x, float z, out float dist, out float s, out float side)
        {
            int last = Points.Count - 2;
            int lo = 0, hi = last;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (Points[mid].z <= z) lo = mid; else hi = mid - 1;
            }
            int start = lo;

            float best = float.MaxValue; s = 0f; side = 0f;
            for (int i = start; i <= last; i++)
            {
                if (i > start) { float lb = Points[i].z - z; if (lb > 0f && lb * lb >= best) break; }
                TestSegment(i, x, z, ref best, ref s, ref side);
            }
            for (int i = start - 1; i >= 0; i--)
            {
                float lb = z - Points[i + 1].z;
                if (lb > 0f && lb * lb >= best) break;
                TestSegment(i, x, z, ref best, ref s, ref side);
            }
            dist = Mathf.Sqrt(best);
        }

        void TestSegment(int i, float x, float z, ref float best, ref float s, ref float side)
        {
            float ax = Points[i].x, az = Points[i].z;
            float bx = Points[i + 1].x, bz = Points[i + 1].z;
            float dx = bx - ax, dz = bz - az;
            float px = x - ax, pz = z - az;
            float t = Mathf.Clamp01((px * dx + pz * dz) / (dx * dx + dz * dz));
            float qx = px - dx * t, qz = pz - dz * t;
            float d2 = qx * qx + qz * qz;
            if (d2 < best)
            {
                best = d2;
                s = (i + t) * Step;
                side = Mathf.Sign(dx * pz - dz * px);
            }
        }

        public float Height(float x, float z)
        {
            Nearest(x, z, out float d, out float s, out _);
            float endF = EndFactor(x, z);
            float floor = FloorAt(s) + 55f * endF;
            float w = HalfWidthAt(s);

            // 入口より手前は山なし（開けた砂漠）
            float mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MouthS - 900f, MouthS - 50f, s));
            // 終点付近は山を高くして「最後の急上昇」を作る
            float endBoost = 1f + 0.22f * endF;

            float mountains = Mountains(x, z) * endBoost;
            float desert = floor + 5f * Mathf.PerlinNoise(x / 190f + o1, z / 95f + o2) + Mesas(x, z) * (1f - mask);
            float high = Mathf.Lerp(desert, Mathf.Max(mountains, floor + 30f), mask);

            float wallRun = 60f + 60f * Mathf.PerlinNoise(x * 0.004f + o2, z * 0.004f + o1);
            float t = Mathf.Clamp01((d - w) / wallRun);
            t = t * t * (3f - 2f * t);

            float bowl = Mathf.Clamp01(d / w);
            float inside = floor + bowl * bowl * 10f + 3f * Mathf.PerlinNoise(x / 40f + o1, z / 40f);

            float h = Mathf.Lerp(inside, high, t);
            // 地層の段差（壁と山）
            float baseH = floor + 15f;
            if (h > baseH) h = Mathf.Max(baseH, Terrace(h, 42f));
            return h;
        }

        float Mountains(float x, float z)
        {
            float n = 0f, amp = 1f, freq = 1f / 1300f, sum = 0f;
            for (int k = 0; k < 4; k++)
            {
                float v = 1f - Mathf.Abs(Mathf.PerlinNoise(x * freq + o1 + k * 13.1f, z * freq + o2 - k * 7.7f) * 2f - 1f);
                v *= v;
                n += v * amp; sum += amp;
                amp *= 0.5f; freq *= 2.1f;
            }
            n /= sum;
            return 265f + n * 320f;
        }

        float Mesas(float x, float z)
        {
            float n = Mathf.PerlinNoise(x / 420f + o2, z / 420f + o1);
            float m = Mathf.Clamp01((n - 0.68f) / 0.06f);
            return m * 110f;
        }

        static float Terrace(float h, float step)
        {
            float k = h / step;
            float f = Mathf.Floor(k);
            float frac = k - f;
            frac = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - 0.45f) / 0.55f));
            return (f + frac) * step;
        }
    }
}
