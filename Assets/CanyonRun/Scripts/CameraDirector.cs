using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEngine;

namespace CanyonRun
{
    // Cinemachine 3.x：追従カメラ + タイトル用の周回カメラ + インパルス（揺れ）
    public class CameraDirector : MonoBehaviour
    {
        public JetController jet;
        public NoiseSettings shakeProfile;

        [Header("Chase")]
        public Vector3 followOffset = new(0f, 3.4f, -17f);
        public float baseFov = 60f;
        public float boostFov = 74f;

        [Header("Title orbit")]
        public float orbitRadius = 30f;
        public float orbitHeight = 5f;
        public float orbitSpeed = 6f;

        CinemachineCamera chase, title, crash;
        Transform titleLook;
        CinemachineBasicMultiChannelPerlin noise;
        CinemachineImpulseSource crashImpulse, bumpImpulse;
        float orbitAngle = 140f;
        float sizeScale = 1f;   // 機体の大きさに合わせたカメラ距離の倍率
        CinemachineFollow follow;

        void Awake()
        {
            var cam = Camera.main;
            if (!cam.TryGetComponent<CinemachineBrain>(out var brain)) brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.6f);

            // 追従カメラ：機体のロールも追う
            chase = new GameObject("CM Chase").AddComponent<CinemachineCamera>();
            chase.transform.SetParent(transform, false);
            chase.Follow = jet.transform;
            chase.Lens = LensSettings.Default;
            chase.Lens.FieldOfView = baseFov;
            chase.Lens.NearClipPlane = 0.5f;
            chase.Lens.FarClipPlane = 9000f;
            follow = chase.gameObject.AddComponent<CinemachineFollow>();
            follow.FollowOffset = followOffset;
            follow.TrackerSettings.BindingMode = BindingMode.LockToTarget;
            follow.TrackerSettings.PositionDamping = new Vector3(0.12f, 0.18f, 0.3f);
            follow.TrackerSettings.AngularDampingMode = AngularDampingMode.Quaternion;
            follow.TrackerSettings.QuaternionDamping = 0.18f;
            var rot = chase.gameObject.AddComponent<CinemachineRotateWithFollowTarget>();
            rot.Damping = 0.12f;
            noise = chase.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            noise.NoiseProfile = shakeProfile;
            noise.AmplitudeGain = 0f;
            noise.FrequencyGain = 1f;
            chase.gameObject.AddComponent<CinemachineImpulseListener>();

            // タイトル：機体のまわりをゆっくり回る
            title = new GameObject("CM Title").AddComponent<CinemachineCamera>();
            title.transform.SetParent(transform, false);
            titleLook = new GameObject("TitleLookTarget").transform;
            titleLook.SetParent(transform, false);
            title.LookAt = titleLook;
            title.Lens = LensSettings.Default;
            title.Lens.FieldOfView = 45f;
            title.Lens.NearClipPlane = 0.5f;
            title.Lens.FarClipPlane = 9000f;
            title.gameObject.AddComponent<CinemachineHardLookAt>();

            // 墜落カメラ：来た方向へ引いて爆発を見せる
            crash = new GameObject("CM Crash").AddComponent<CinemachineCamera>();
            crash.transform.SetParent(transform, false);
            crash.Lens = LensSettings.Default;
            crash.Lens.FieldOfView = 55f;
            crash.Lens.NearClipPlane = 0.5f;
            crash.Lens.FarClipPlane = 9000f;
            crash.gameObject.AddComponent<CinemachineHardLookAt>();
            crash.gameObject.AddComponent<CinemachineImpulseListener>();
            SetPriority(crash, 0);

            crashImpulse = MakeImpulse("CrashImpulse", CinemachineImpulseDefinition.ImpulseShapes.Explosion, 1.2f);
            bumpImpulse = MakeImpulse("BumpImpulse", CinemachineImpulseDefinition.ImpulseShapes.Bump, 0.25f);

            ShowTitle(true);
        }

        CinemachineImpulseSource MakeImpulse(string name, CinemachineImpulseDefinition.ImpulseShapes shape, float dur)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<CinemachineImpulseSource>();
            s.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            s.ImpulseDefinition.ImpulseShape = shape;
            s.ImpulseDefinition.ImpulseDuration = dur;
            return s;
        }

        public void ShowTitle(bool on)
        {
            SetPriority(title, on ? 20 : 0);
            SetPriority(chase, 10);
            SetPriority(crash, 0);
        }

        public void ShowCrash(Vector3 at, Vector3 cameraPos)
        {
            var look = new GameObject("CrashLook").transform;
            look.SetParent(transform, false);
            look.position = at;
            if (crash.LookAt != null) Destroy(crash.LookAt.gameObject);
            crash.LookAt = look;
            crash.transform.position = cameraPos;
            crash.PreviousStateIsValid = false;
            SetPriority(crash, 30);
        }

        static void SetPriority(CinemachineCamera c, int v)
        {
            var p = c.Priority; p.Enabled = true; p.Value = v; c.Priority = p;
        }

        // 機体の大きさに合わせて、追従カメラとタイトルカメラの距離を変える（1 = 全長 15.7m の基準機）
        public void FitToAircraft(float scale)
        {
            sizeScale = Mathf.Max(0.1f, scale);
            if (follow != null) follow.FollowOffset = followOffset * sizeScale;
        }

        public void SnapChase()
        {
            chase.PreviousStateIsValid = false;
        }

        public void Crash(Vector3 at) => crashImpulse.GenerateImpulseAt(at, Random.onUnitSphere * 2.5f);
        public void Bump(float force) => bumpImpulse.GenerateImpulseAt(jet.transform.position, Vector3.down * force);

        void LateUpdate()
        {
            // 周回カメラ
            orbitAngle += orbitSpeed * Time.unscaledDeltaTime;
            Vector3 c = jet.transform.position;
            Vector3 o = Quaternion.Euler(0f, orbitAngle, 0f) * (Vector3.forward * orbitRadius * sizeScale);
            title.transform.position = c + o + Vector3.up * orbitHeight * sizeScale;
            titleLook.position = c + Vector3.up * 6f * sizeScale; // 機体を画面の下寄りに

            // 速度感：ブーストで画角を広げ、細かく揺らす
            float b = jet.Boost01;
            float speed01 = Mathf.InverseLerp(jet.minSpeed, jet.boostSpeed, jet.Speed);
            chase.Lens.FieldOfView = Mathf.Lerp(chase.Lens.FieldOfView, Mathf.Lerp(baseFov, boostFov, b), 1f - Mathf.Exp(-4f * Time.deltaTime));
            float lowShake = jet.AGL < 30f ? Mathf.InverseLerp(30f, 5f, jet.AGL) * 0.35f : 0f;
            noise.AmplitudeGain = (jet.Crashed || jet.Frozen) ? 0f : 0.08f + speed01 * 0.25f + b * 0.25f + lowShake;
        }
    }
}
