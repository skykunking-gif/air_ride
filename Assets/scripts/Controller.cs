using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// キーボード／ゲームパッド入力で飛行機のスロットル・ピッチ・ロール・ヨーを操作し、前進と失速時の降下を処理するアーケード式の操縦スクリプト
[RequireComponent(typeof(Rigidbody))]
public class AirplaneController : MonoBehaviour
{
    [Header("Speed")]
    [SerializeField] float minSpeed = 15f;
    [SerializeField] float maxSpeed = 70f;
    [SerializeField] float acceleration = 20f;
    [SerializeField] float stallSpeed = 25f;
    [SerializeField] float stallSink = 12f;

    [Header("Rotation (deg/sec)")]
    [SerializeField] float pitchSpeed = 60f;
    [SerializeField] float rollSpeed = 100f;
    [SerializeField] float yawSpeed = 35f;
    [SerializeField] float inputSmoothing = 6f;

    Rigidbody rb;
    float speed;
    float throttleInput, pitchInput, rollInput, yawInput;
    float pitch, roll, yaw;

    public float Speed => speed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        speed = (minSpeed + maxSpeed) * 0.5f;
    }

    void Update()
    {
        ReadInput();

        float t = inputSmoothing * Time.deltaTime;
        pitch = Mathf.Lerp(pitch, pitchInput, t);
        roll = Mathf.Lerp(roll, rollInput, t);
        yaw = Mathf.Lerp(yaw, yawInput, t);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        speed = Mathf.Clamp(speed + throttleInput * acceleration * dt, minSpeed, maxSpeed);

        Quaternion delta = Quaternion.Euler(pitch * pitchSpeed * dt, yaw * yawSpeed * dt, roll * rollSpeed * dt);
        rb.MoveRotation(rb.rotation * delta);

        float sink = Mathf.Lerp(stallSink, 0f, Mathf.Clamp01(speed / stallSpeed));
        rb.linearVelocity = transform.forward * speed + Vector3.down * sink;
    }

    void ReadInput()
    {
#if ENABLE_INPUT_SYSTEM
        throttleInput = pitchInput = rollInput = yawInput = 0f;

        // キーボード
        var k = Keyboard.current;
        if (k != null)
        {
            throttleInput += Axis(k.leftShiftKey.isPressed, k.leftCtrlKey.isPressed);
            pitchInput += Axis(k.wKey.isPressed || k.upArrowKey.isPressed, k.sKey.isPressed || k.downArrowKey.isPressed);
            rollInput += Axis(k.aKey.isPressed || k.leftArrowKey.isPressed, k.dKey.isPressed || k.rightArrowKey.isPressed);
            yawInput += Axis(k.eKey.isPressed, k.qKey.isPressed);
        }

        // ゲームパッド：左スティック/十字キー = ピッチ・ロール、LB/RB・右スティック = ヨー、RT 加速 / LT 減速
        var gp = Gamepad.current;
        if (gp != null)
        {
            Vector2 ls = gp.leftStick.ReadValue() + gp.dpad.ReadValue();
            pitchInput += ls.y;    // W と同じ向き（スティック前 = 機首下げ）
            rollInput += -ls.x;    // A と同じ向き（スティック左 = 左ロール）
            yawInput += Axis(gp.rightShoulder.isPressed, gp.leftShoulder.isPressed) + gp.rightStick.ReadValue().x * 0.6f;
            throttleInput += gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
        }

        throttleInput = Mathf.Clamp(throttleInput, -1f, 1f);
        pitchInput = Mathf.Clamp(pitchInput, -1f, 1f);
        rollInput = Mathf.Clamp(rollInput, -1f, 1f);
        yawInput = Mathf.Clamp(yawInput, -1f, 1f);
#else
        throttleInput = Axis(Input.GetKey(KeyCode.LeftShift), Input.GetKey(KeyCode.LeftControl));
        pitchInput = Axis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S));
        rollInput = Axis(Input.GetKey(KeyCode.A), Input.GetKey(KeyCode.D));
        yawInput = Axis(Input.GetKey(KeyCode.E), Input.GetKey(KeyCode.Q));
#endif
    }

    static float Axis(bool positive, bool negative)
    {
        return (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
