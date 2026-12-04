using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class RemMovimiento : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float velocidad = 2.4f;
    [SerializeField, Min(0.1f)] private float velocidadCorrer = 4.6f;
    [SerializeField] private float velocidadDeGiro = 720f;

    private static readonly int Marcha = Animator.StringToHash("Marcha");
    private static readonly int Caminando = Animator.StringToHash("Caminando");
    private CharacterController controlador;
    private Animator animador;
    private bool tieneMarcha;
    private bool tieneAnimacionDeCaminar;
    private float velocidadVertical;

    private void Awake()
    {
        controlador = GetComponent<CharacterController>();
        animador = GetComponentInChildren<Animator>();

        if (animador == null || animador.runtimeAnimatorController == null)
            return;

        var parametros = animador.parameters;
        tieneMarcha = System.Array.Exists(parametros, p =>
            p.nameHash == Marcha && p.type == AnimatorControllerParameterType.Float);
        tieneAnimacionDeCaminar = System.Array.Exists(parametros, p =>
            p.nameHash == Caminando && p.type == AnimatorControllerParameterType.Bool);
    }

    private void Update()
    {
        float tiempo = Time.deltaTime;
        Vector3 teclas = Vector3.ClampMagnitude(LeerControles(out bool correr), 1f);
        Vector3 direccion = teclas;

        if (Camera.main != null)
        {
            Vector3 frente = Vector3.ProjectOnPlane(
                Camera.main.transform.forward, Vector3.up).normalized;
            Vector3 derecha = Vector3.Cross(Vector3.up, frente);
            direccion = frente * teclas.z + derecha * teclas.x;
        }

        if (direccion.sqrMagnitude > 0.01f)
        {
            Quaternion destino = Quaternion.LookRotation(direccion);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, destino, velocidadDeGiro * tiempo);
        }

        if (controlador.isGrounded && velocidadVertical < 0f)
            velocidadVertical = -2f;

        velocidadVertical += Physics.gravity.y * tiempo;
        float velocidadActual = correr ? Mathf.Max(velocidad, velocidadCorrer) : velocidad;
        Vector3 movimiento = direccion * velocidadActual;
        movimiento.y = velocidadVertical;
        controlador.Move(movimiento * tiempo);

        Vector3 desplazamiento = controlador.velocity;
        desplazamiento.y = 0f;
        if (tieneMarcha)
        {
            float avance = Mathf.Clamp01(desplazamiento.magnitude /
                Mathf.Max(velocidadActual, 0.1f));
            float marcha = avance * (correr ? 2f : 1f);
            animador.SetFloat(Marcha, marcha, 0.08f, tiempo);
        }
        else if (tieneAnimacionDeCaminar)
        {
            animador.SetBool(Caminando, desplazamiento.sqrMagnitude > 0.01f);
        }
    }

    private static Vector3 LeerControles(out bool correr)
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        if (teclado == null)
        {
            correr = false;
            return Vector3.zero;
        }

        correr = teclado.leftShiftKey.isPressed || teclado.rightShiftKey.isPressed;
        float x = (teclado.dKey.isPressed ? 1f : 0f)
                - (teclado.aKey.isPressed ? 1f : 0f);
        float z = (teclado.wKey.isPressed ? 1f : 0f)
                - (teclado.sKey.isPressed ? 1f : 0f);
#else
        correr = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float x = (Input.GetKey(KeyCode.D) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float z = (Input.GetKey(KeyCode.W) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) ? 1f : 0f);
#endif
        return new Vector3(x, 0f, z);
    }
}
