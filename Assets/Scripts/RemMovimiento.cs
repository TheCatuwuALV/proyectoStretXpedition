using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class RemMovimiento : MonoBehaviour
{
    [SerializeField] private float velocidad = 2.4f;
    [SerializeField] private float velocidadDeGiro = 720f;

    private static readonly int Caminando = Animator.StringToHash("Caminando");
    private CharacterController controlador;
    private Animator animador;
    private bool tieneAnimacionDeCaminar;
    private float velocidadVertical;

    private void Awake()
    {
        controlador = GetComponent<CharacterController>();
        animador = GetComponentInChildren<Animator>();

        tieneAnimacionDeCaminar = animador != null &&
            animador.runtimeAnimatorController != null &&
            System.Array.Exists(animador.parameters, p =>
                p.nameHash == Caminando &&
                p.type == AnimatorControllerParameterType.Bool);
    }

    private void Update()
    {
        float tiempo = Time.deltaTime;
        Vector3 teclas = Vector3.ClampMagnitude(LeerWASD(), 1f);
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
        Vector3 movimiento = direccion * velocidad;
        movimiento.y = velocidadVertical;
        controlador.Move(movimiento * tiempo);

        if (tieneAnimacionDeCaminar)
        {
            Vector3 desplazamiento = controlador.velocity;
            desplazamiento.y = 0f;
            animador.SetBool(Caminando, desplazamiento.sqrMagnitude > 0.01f);
        }
    }

    private static Vector3 LeerWASD()
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        if (teclado == null) return Vector3.zero;

        float x = (teclado.dKey.isPressed ? 1f : 0f)
                - (teclado.aKey.isPressed ? 1f : 0f);
        float z = (teclado.wKey.isPressed ? 1f : 0f)
                - (teclado.sKey.isPressed ? 1f : 0f);
#else
        float x = (Input.GetKey(KeyCode.D) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        float z = (Input.GetKey(KeyCode.W) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) ? 1f : 0f);
#endif
        return new Vector3(x, 0f, z);
    }
}