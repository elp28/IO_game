using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    [SerializeField] float speed = 5f;
    [Tooltip("Velocidade de giro (0 = instantâneo). Valores ~5-15 deixam o nado suave.")]
    [SerializeField] float rotationSpeed = 5f;
    [SerializeField] Joystick joy;

    [Header("Sensação de nado")]
    [Tooltip("Quão rápido atinge a velocidade máxima (maior = mais responsivo).")]
    [SerializeField] float acceleration = 12f;
    [Tooltip("Quão rápido desacelera ao soltar o controle (menor = desliza mais na água).")]
    [SerializeField] float deceleration = 6f;
    [SerializeField] float bubbleInterval = 0.22f;

    Rigidbody2D rb;
    Vector2 input;
    Vector2 velocity;
    bool isMoving;
    Animator anim;
    SpriteRenderer sp;
    bool isLeft;
    float nextBubble;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sp = GetComponent<SpriteRenderer>();
        if (joy == null) joy = FindFirstObjectByType<Joystick>();
    }

    void OnEnable()
    {
        // A cutscene inicial vira o mergulhador pelo eixo Y (eulerAngles.y = 180).
        // Convertemos isso pra rotação Z + flip, que é o que o movimento usa,
        // senão o sprite ficaria espelhado pra sempre.
        Vector3 e = transform.eulerAngles;
        if (Mathf.Abs(Mathf.DeltaAngle(e.y, 180f)) < 1f)
        {
            transform.eulerAngles = new Vector3(0f, 0f, 180f - e.z);
            isLeft = true;
        }
    }

    void OnDisable()
    {
        input = Vector2.zero;
        velocity = Vector2.zero;
        isMoving = false;
        if (anim != null) anim.SetBool("isSwimming", false);
    }

    void Update()
    {
        input = ReadInput();
        isMoving = input.sqrMagnitude > 0.0025f;

        float targetAngle;
        if (isMoving)
        {
            targetAngle = Mathf.Atan2(input.y, input.x) * Mathf.Rad2Deg;
            if (input.x < -0.01f) isLeft = true;
            else if (input.x > 0.01f) isLeft = false;
        }
        else
        {
            targetAngle = isLeft ? 180f : 0f;
        }

        float angle = rotationSpeed <= 0f
            ? targetAngle
            : Mathf.LerpAngle(rb.rotation, targetAngle, 1f - Mathf.Exp(-rotationSpeed * 2f * Time.deltaTime));
        rb.rotation = angle;

        // Vira o sprite conforme o lado pra onde está olhando (sem ficar de cabeça pra baixo)
        if (sp != null)
        {
            sp.flipX = false;
            sp.flipY = Mathf.Cos(angle * Mathf.Deg2Rad) < 0f;
        }

        if (anim != null) anim.SetBool("isSwimming", isMoving);

        // Rastro de bolhas ao nadar
        if (isMoving && Time.time >= nextBubble)
        {
            nextBubble = Time.time + bubbleInterval * Random.Range(0.8f, 1.3f);
            Vector3 back = transform.position - (Vector3)(input.normalized * 0.45f);
            FX.Bubbles(back, 1, 0.12f);
        }
    }

    void FixedUpdate()
    {
        Vector2 target = input * speed;
        float rate = isMoving ? acceleration : deceleration;
        velocity = Vector2.Lerp(velocity, target, 1f - Mathf.Exp(-rate * Time.fixedDeltaTime));
        if (!isMoving && velocity.sqrMagnitude < 0.0004f) velocity = Vector2.zero;

        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    /// <summary>Joystick na tela + teclado (WASD/setas) pra testar no PC.</summary>
    private Vector2 ReadInput()
    {
        Vector2 v = Vector2.zero;
        if (joy != null) v = new Vector2(joy.Horizontal, joy.Vertical);

        if (v.sqrMagnitude < 0.0025f)
        {
            float x = 0f, y = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            v = new Vector2(x, y);
        }

        return Vector2.ClampMagnitude(v, 1f);
    }
}
