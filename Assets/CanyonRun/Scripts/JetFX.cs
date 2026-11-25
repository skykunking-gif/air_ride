using UnityEngine;

namespace CanyonRun
{
    // 機体のエフェクト。すべて使い回し（Instantiate しない）
    [RequireComponent(typeof(JetController))]
    public class JetFX : MonoBehaviour
    {
        public Transform model;
        public Material particleAlpha;
        public Material particleAdditive;
        public Material trailMaterial;

        JetController jet;
        ParticleSystem burner, dust, explosion, smoke, burst;
        TrailRenderer trailL, trailR;
        Bounds localBounds;

        // いまのモデルの大きさ（Jet のローカル座標）と、基準機（全長 15.7m）に対する大きさの比
        public const float ReferenceSize = 15.7f;
        public Bounds ModelBounds => localBounds;
        public float SizeFactor => Mathf.Max(0.1f, Mathf.Max(localBounds.size.z, localBounds.size.x * 0.8f) / ReferenceSize);

        void Awake()
        {
            jet = GetComponent<JetController>();
            burner = MakeBurner(Vector3.zero);
            trailL = MakeTrail("TrailL", Vector3.zero);
            trailR = MakeTrail("TrailR", Vector3.zero);
            dust = MakeDust();
            explosion = MakeExplosion();
            smoke = MakeSmoke();
            burst = MakeBurst();
            Layout();
        }

        // 機体を差し替えたとき、噴射口と翼端の位置を新しいモデルに合わせる
        public void SetModel(Transform m)
        {
            model = m;
            localBounds = ComputeLocalBounds();
            if (burner == null) return;   // Awake 前なら Awake で配置される
            Layout();
        }

        void Layout()
        {
            localBounds = ComputeLocalBounds();
            // 噴射炎と翼端の雲は機体の大きさに合わせて太さを変える
            float k = SizeFactor;
            burner.transform.localScale = Vector3.one * k;
            trailL.widthMultiplier = trailR.widthMultiplier = k;
            float halfSpan = localBounds.extents.x * 0.97f;
            float tailZ = localBounds.min.z + 0.3f;
            float wingZ = localBounds.center.z - localBounds.extents.z * 0.35f;
            burner.transform.localPosition = new Vector3(0f, localBounds.center.y, tailZ);
            trailL.transform.localPosition = new Vector3(-halfSpan, localBounds.center.y, wingZ);
            trailR.transform.localPosition = new Vector3(halfSpan, localBounds.center.y, wingZ);
            burner.Clear();
            trailL.Clear(); trailR.Clear();
        }

        Bounds ComputeLocalBounds()
        {
            var b = new Bounds(Vector3.zero, Vector3.one);
            bool first = true;
            var root = model ? model : transform;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                    var p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        void LateUpdate()
        {
            bool alive = !jet.Crashed && !jet.Frozen;

            // アフターバーナー：ブーストで伸びる
            var em = burner.emission;
            em.rateOverTime = alive ? Mathf.Lerp(40f, 220f, jet.Boost01) : 0f;
            var main = burner.main;
            main.startSpeed = Mathf.Lerp(12f, 40f, jet.Boost01);
            main.startSize = Mathf.Lerp(0.9f, 1.8f, jet.Boost01);

            // 高G で翼端に雲（ベイパートレイル）
            bool vapor = alive && jet.GForce > 3.2f;
            trailL.emitting = trailR.emitting = vapor;

            // 低空飛行で地面に砂煙
            var dem = dust.emission;
            if (alive && jet.AGL < 32f)
            {
                dust.transform.position = jet.GroundPoint + Vector3.up * 1.5f;
                dem.rateOverTime = Mathf.Lerp(120f, 10f, jet.AGL / 32f);
            }
            else dem.rateOverTime = 0f;
        }

        public void Explode(Vector3 point)
        {
            if (model) model.gameObject.SetActive(false);
            trailL.emitting = trailR.emitting = false;
            explosion.transform.position = point;
            smoke.transform.position = point;
            explosion.Clear(); smoke.Clear();
            explosion.Play(); smoke.Play();
        }

        public void GateBurst(Vector3 pos, Quaternion rot, float radius, Color c)
        {
            burst.transform.SetPositionAndRotation(pos, rot);
            var sh = burst.shape; sh.radius = radius;
            var m = burst.main; m.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Palette.UiLight, 0.5f));
            burst.Emit(60);
        }

        public void ResetFX()
        {
            if (model) model.gameObject.SetActive(true);
            foreach (var p in new[] { burner, dust, explosion, smoke, burst }) p.Clear();
            trailL.Clear(); trailR.Clear();
            burner.Play(); dust.Play();
        }

        // ---------- 生成 ----------
        ParticleSystem NewSystem(string name, Transform parent, Vector3 localPos, Material mat, bool worldSpace = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.playOnAwake = false;
            main.maxParticles = 600;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static AnimationCurve Shrink() => new(new Keyframe(0f, 1f), new Keyframe(1f, 0f));

        static Gradient Grad(Color a, Color b, float a0 = 1f, float a1 = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a1, 1f) });
            return g;
        }

        ParticleSystem MakeBurner(Vector3 localPos)
        {
            var ps = NewSystem("Afterburner", transform, localPos, particleAdditive, worldSpace: false);
            var m = ps.main;
            m.startLifetime = 0.18f; m.startSpeed = 14f; m.startSize = 1f; m.loop = true;
            m.startColor = Palette.Flame * 2.2f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4f; sh.radius = 0.35f;
            sh.rotation = new Vector3(0f, 180f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad(Palette.Flame * 2.5f, Palette.Warn, 1f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, Shrink());
            ps.Play();
            return ps;
        }

        TrailRenderer MakeTrail(string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = trailMaterial != null ? trailMaterial : particleAlpha;
            t.time = 0.7f;
            t.minVertexDistance = 1.5f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 0f));
            t.colorGradient = Grad(Palette.Vapor, Palette.Vapor, 0.75f, 0f);
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.emitting = false;
            return t;
        }

        ParticleSystem MakeDust()
        {
            var ps = NewSystem("LowPassDust", null, Vector3.zero, particleAlpha);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            m.startSize = new ParticleSystem.MinMaxCurve(4f, 9f);
            m.startColor = Palette.WithAlpha(Palette.SandPale, 0.55f);
            m.gravityModifier = -0.05f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Grad(Palette.SandPale, Palette.Sand, 0.5f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));
            var em = ps.emission; em.rateOverTime = 0f;
            ps.Play();
            return ps;
        }

        ParticleSystem MakeExplosion()
        {
            var ps = NewSystem("Explosion", null, Vector3.zero, particleAdditive);
            var m = ps.main;
            m.loop = false; m.duration = 0.6f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(10f, 45f);
            m.startSize = new ParticleSystem.MinMaxCurve(5f, 14f);
            m.startColor = new ParticleSystem.MinMaxGradient(Palette.Flame * 3f, Palette.Warn * 2f);
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Grad(Palette.Flame, Palette.Warn, 1f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, Shrink());
            return ps;
        }

        ParticleSystem MakeSmoke()
        {
            var ps = NewSystem("Smoke", null, Vector3.zero, particleAlpha);
            var m = ps.main;
            m.loop = false; m.duration = 2.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            m.startSize = new ParticleSystem.MinMaxCurve(8f, 16f);
            m.startColor = Palette.WithAlpha(Palette.RockShadow, 0.8f);
            m.gravityModifier = -0.15f;
            var em = ps.emission; em.rateOverTime = 25f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 4f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Grad(Palette.RockShadow, Palette.Haze, 0.8f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f)));
            return ps;
        }

        ParticleSystem MakeBurst()
        {
            var ps = NewSystem("GateBurst", null, Vector3.zero, particleAdditive);
            var m = ps.main;
            m.loop = false;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(8f, 22f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 24f; sh.radiusThickness = 0f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Grad(Color.white, Color.white, 1f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, Shrink());
            ps.Play();
            return ps;
        }
    }
}
