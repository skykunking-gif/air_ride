using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CanyonRun
{
    // アーケード寄りのフライトモデル。衝突は SphereCast で判定（Rigidbody なし）
    public class JetController : MonoBehaviour
    {
        [Header("Speed (m/s)")]
        public float minSpeed = 75f;
        public float cruiseSpeed = 118f;
        public float boostSpeed = 175f;
        public float accel = 28f;
        public float decel = 34f;
        public float climbDrag = 6f;

        [Header("Rates (deg/s)")]
        public float pitchRate = 78f;
        public float rollRate = 200f;
        public float yawRate = 26f;
        public float bankTurnAssist = 32f;   // バンクするだけで少し曲がる補助
        public float autoLevel = 55f;        // ロール入力なしで水平に戻る
        public float response = 7f;

        [Header("Controls")]
        public bool invertPitch = false;     // false: S/スティック手前 = 機首上げ

        [Header("Collision")]
        public float collisionRadius = 2.4f;
        public LayerMask terrainMask = ~0;

        public float Speed { get; private set; }
        public float GForce { get; private set; } = 1f;
        public float AGL { get; private set; } = 100f;
        public Vector3 GroundPoint { get; private set; }
        public float Boost01 { get; private set; }
        public float Throttle01 { get; private set; }
        public bool ControlsEnabled { get; set; }
        public bool Frozen { get; set; } = true;
        public bool Crashed { get; private set; }

        public event Action<Vector3, Vector3> OnCrash; // 位置, 法線

        // 検証・デモ用の自動操縦（null で無効）
        public Func<Vector3> AutopilotTarget;

        Vector3 inputSmoothed;   // x=pitch(+上げ) y=yaw z=roll(+右)
        Vector3 rateNow;
        float speedVel;

        public void ResetTo(Vector3 pos, Quaternion rot)
        {
            transform.SetPositionAndRotation(pos, rot);
            Speed = cruiseSpeed;
            inputSmoothed = rateNow = Vector3.zero;
            GForce = 1f; Boost01 = 0f;
            Crashed = false;
        }

        void Update()
        {
            if (Frozen || Crashed) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            ReadInput(out float pitch, out float roll, out float yaw, out float boost, out float brake);
            if (AutopilotTarget != null) Autopilot(out pitch, out roll, out yaw, out boost, out brake);
            if (!ControlsEnabled && AutopilotTarget == null) { pitch = roll = yaw = brake = 0f; boost = 0f; }

            float k = 1f - Mathf.Exp(-response * dt);
            inputSmoothed = Vector3.Lerp(inputSmoothed, new Vector3(pitch, yaw, roll), k);

            // 角速度
            Vector3 up = transform.up, right = transform.right;
            rateNow = new Vector3(inputSmoothed.x * pitchRate, inputSmoothed.y * yawRate, inputSmoothed.z * rollRate);
            transform.Rotate(-rateNow.x * dt, rateNow.y * dt, -rateNow.z * dt, Space.Self);

            // バンク旋回の補助（右翼が上がる = 左バンク → 左へ）
            float bank = right.y;
            transform.Rotate(Vector3.up, -bank * bankTurnAssist * dt * Mathf.Clamp01(up.y + 0.3f), Space.World);

            // 自動水平
            if (Mathf.Abs(roll) < 0.1f && up.y > 0.2f)
                transform.Rotate(0f, 0f, -bank * autoLevel * dt * Mathf.Clamp01(Mathf.Abs(bank) * 3f), Space.Self);

            // 速度
            Boost01 = Mathf.MoveTowards(Boost01, boost, dt * 3f);
            float target = Mathf.Lerp(cruiseSpeed, boostSpeed, boost);
            target = Mathf.Lerp(target, minSpeed, brake);
            Throttle01 = Mathf.InverseLerp(minSpeed, boostSpeed, target);
            Speed = Mathf.MoveTowards(Speed, target, (target > Speed ? accel : decel) * dt);
            Speed -= transform.forward.y * climbDrag * dt;
            Speed = Mathf.Clamp(Speed, minSpeed * 0.9f, boostSpeed * 1.1f);

            // G（機首上げの角速度 × 速度 + 重力成分）
            float gNow = up.y + (rateNow.x * Mathf.Deg2Rad * Speed) / 9.81f + Mathf.Abs(bank) * bankTurnAssist * Mathf.Deg2Rad * Speed / 9.81f * 0.5f;
            GForce = Mathf.Lerp(GForce, gNow, 1f - Mathf.Exp(-6f * dt));

            // 移動と衝突
            Vector3 delta = transform.forward * (Speed * dt);
            if (Physics.SphereCast(transform.position, collisionRadius, delta.normalized, out var hit, delta.magnitude, terrainMask, QueryTriggerInteraction.Ignore))
            {
                transform.position += delta.normalized * hit.distance;
                Crashed = true;
                OnCrash?.Invoke(hit.point, hit.normal);
                return;
            }
            transform.position += delta;

            if (Physics.Raycast(transform.position, Vector3.down, out var g, 2000f, terrainMask, QueryTriggerInteraction.Ignore))
            {
                AGL = g.distance; GroundPoint = g.point;
            }
            else { AGL = 2000f; GroundPoint = transform.position + Vector3.down * 2000f; }
        }

        void ReadInput(out float pitch, out float roll, out float yaw, out float boost, out float brake)
        {
            pitch = roll = yaw = boost = brake = 0f;
            var kb = Keyboard.current;
            if (kb != null)
            {
                // S/↓ = 機首上げ（操縦桿を手前に引く）
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) pitch += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) pitch -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) roll += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) roll -= 1f;
                if (kb.eKey.isPressed) yaw += 1f;
                if (kb.qKey.isPressed) yaw -= 1f;
                if (kb.leftShiftKey.isPressed || kb.spaceKey.isPressed) boost = 1f;
                if (kb.leftCtrlKey.isPressed) brake = 1f;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                // 左スティック（十字キーでも可）
                Vector2 ls = gp.leftStick.ReadValue() + gp.dpad.ReadValue();
                pitch += -ls.y;   // スティック手前 = 機首上げ
                roll += ls.x;
                yaw += (gp.rightShoulder.isPressed ? 1f : 0f) - (gp.leftShoulder.isPressed ? 1f : 0f);
                yaw += gp.rightStick.ReadValue().x * 0.6f;
                // RT / A = ブースト、LT / X = 減速
                boost = Mathf.Max(boost, gp.rightTrigger.ReadValue(), gp.buttonSouth.isPressed ? 1f : 0f);
                brake = Mathf.Max(brake, gp.leftTrigger.ReadValue(), gp.buttonWest.isPressed ? 1f : 0f);
            }
            if (invertPitch) pitch = -pitch;
            pitch = Mathf.Clamp(pitch, -1f, 1f);
            roll = Mathf.Clamp(roll, -1f, 1f);
            yaw = Mathf.Clamp(yaw, -1f, 1f);
            boost = Mathf.Clamp01(boost);
            brake = Mathf.Clamp01(brake);
        }

        void Autopilot(out float pitch, out float roll, out float yaw, out float boost, out float brake)
        {
            Vector3 to = AutopilotTarget() - transform.position;
            Vector3 local = transform.InverseTransformDirection(to.normalized);
            // 目標方向へ機首を向けるためのバンク角
            float desiredBank = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(local.y, 0.05f) + 0.25f) * Mathf.Rad2Deg, -80f, 80f);
            if (Mathf.Abs(local.x) < 0.02f) desiredBank = 0f;
            float currentBank = -Mathf.Asin(Mathf.Clamp(transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;
            roll = Mathf.Clamp((desiredBank - currentBank) / 30f, -1f, 1f);
            pitch = Mathf.Clamp(local.y * 4f + Mathf.Abs(local.x) * 1.5f, -1f, 1f);
            yaw = Mathf.Clamp(local.x * 2f, -1f, 1f);
            boost = 0f; brake = 0f;
        }
    }
}
