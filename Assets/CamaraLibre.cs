using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

public class CamaraLibre : MonoBehaviour
{
    [Header("Movimiento")]
    public float velocidad = 25f;
    public float multiplicadorRapido = 3f;
    public bool soloHorizontal = false;     // true: W/S avanzan sin subir ni bajar

    [Header("Mirada")]
    public float sensibilidad = 2f;
    public float limiteVertical = 89f;

    [Header("Vista inicial")]
    public bool aplicarVistaInicial = true;
    public Vector3 posicionInicial = new Vector3(49.5f, 70f, -85f);
    public Vector3 rotacionInicial = new Vector3(57f, 0f, 0f);
    public float campoVision = 60f;

    private float yaw;
    private float pitch;
    private Vector3 posReset;
    private float yawReset;
    private float pitchReset;

    void Start()
    {
        Camera cam = GetComponent<Camera>();
        if (aplicarVistaInicial)
        {
            if (cam != null)
            {
                cam.orthographic = false;
                cam.fieldOfView = campoVision;
            }
            transform.position = posicionInicial;
            transform.rotation = Quaternion.Euler(rotacionInicial);
        }

        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;

        posReset = transform.position;
        yawReset = yaw;
        pitchReset = pitch;
    }

    void Update()
    {
        // ---- Mirada: mantener clic derecho ----
        if (BotonDerecho())
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Vector2 d = DeltaRaton() * sensibilidad;
            yaw += d.x;
            pitch = Mathf.Clamp(pitch - d.y, -limiteVertical, limiteVertical);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ---- Reiniciar vista ----
        if (ResetPresionado())
        {
            transform.position = posReset;
            yaw = yawReset;
            pitch = pitchReset;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // ---- Movimiento relativo a hacia donde mira la camara ----
        Vector2 mov = EjesMovimiento();   // x = derecha/izquierda, y = adelante/atras
        float vertical = EjeVertical();   // subir/bajar

        Vector3 adelante = transform.forward;
        Vector3 derecha = transform.right;

        if (soloHorizontal)
        {
            adelante = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (adelante.sqrMagnitude < 0.01f)
            {
                // Mirando casi recto hacia abajo: "adelante" es la parte de arriba de la pantalla
                adelante = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            }
            adelante.Normalize();
            derecha = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        }

        Vector3 dir = adelante * mov.y + derecha * mov.x + Vector3.up * vertical;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        float v = velocidad * (Rapido() ? multiplicadorRapido : 1f);
        transform.position += dir * v * Time.deltaTime;
    }

    // ------------------------------------------------------------
    // ENTRADA: funciona con el sistema de input nuevo o el clasico
    // ------------------------------------------------------------
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    bool BotonDerecho()
    {
        return Mouse.current != null && Mouse.current.rightButton.isPressed;
    }

    Vector2 DeltaRaton()
    {
        if (Mouse.current == null) return Vector2.zero;
        return Mouse.current.delta.ReadValue() * 0.1f;
    }

    Vector2 EjesMovimiento()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }

    float EjeVertical()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return 0f;
        return (k.eKey.isPressed ? 1f : 0f) - (k.qKey.isPressed ? 1f : 0f);
    }

    bool Rapido()
    {
        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
    }

    bool ResetPresionado()
    {
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
    }
#else
    bool BotonDerecho()
    {
        return Input.GetMouseButton(1);
    }

    Vector2 DeltaRaton()
    {
        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
    }

    Vector2 EjesMovimiento()
    {
        float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        return new Vector2(x, y);
    }

    float EjeVertical()
    {
        return (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
    }

    bool Rapido()
    {
        return Input.GetKey(KeyCode.LeftShift);
    }

    bool ResetPresionado()
    {
        return Input.GetKeyDown(KeyCode.R);
    }
#endif
}