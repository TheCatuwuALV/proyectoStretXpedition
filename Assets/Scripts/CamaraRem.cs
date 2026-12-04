using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CamaraRem : MonoBehaviour
{
    [SerializeField] private Transform objetivo;
    [SerializeField] private float distancia = 3f;
    [SerializeField] private float altura = 1.45f;
    [SerializeField] private float sensibilidad = 0.15f;

    [Header("Zoom")]
    [SerializeField, Min(0.1f)] private float distanciaMinima = 1.2f;
    [SerializeField, Min(0.1f)] private float distanciaMaxima = 5f;
    [SerializeField, Min(0.01f)] private float pasoZoom = 0.35f;
    [SerializeField, Min(0.01f)] private float velocidadZoom = 4f;

    private float giro;
    private float inclinacion = 12f;
    private float distanciaActual;
    private float distanciaObjetivo;
    private bool vistaPreparada;

    private void OnValidate()
    {
        distanciaMaxima = Mathf.Max(distanciaMinima, distanciaMaxima);
    }

    private void Start()
    {
        PrepararVista();
    }

    private void PrepararVista()
    {
        if (vistaPreparada)
            return;

        vistaPreparada = true;
        distanciaActual = Mathf.Clamp(distancia, distanciaMinima, distanciaMaxima);
        distanciaObjetivo = distanciaActual;

        if (objetivo != null)
            giro = objetivo.eulerAngles.y;
    }

    private void LateUpdate()
    {
        if (objetivo == null) return;

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        Vector2 delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
        float rueda = mouse != null ? mouse.scroll.ReadValue().y : 0f;
        bool clic = mouse != null && mouse.leftButton.wasPressedThisFrame;
        var teclado = Keyboard.current;
        bool escape = teclado != null && teclado.escapeKey.wasPressedThisFrame;
#else
        Vector2 delta = new Vector2(
            Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 15f;
        float rueda = Input.mouseScrollDelta.y;
        bool clic = Input.GetMouseButtonDown(0);
        bool escape = Input.GetKeyDown(KeyCode.Escape);
#endif

        if (escape)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (clic && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (Cursor.lockState == CursorLockMode.Locked)
        {
            giro += delta.x * sensibilidad;
            inclinacion = Mathf.Clamp(inclinacion - delta.y * sensibilidad, -5f, 55f);
        }

        float paso = Mathf.Clamp(rueda, -1f, 1f) * pasoZoom;
        distanciaObjetivo = Mathf.Clamp(
            distanciaObjetivo - paso, distanciaMinima, distanciaMaxima);
        distanciaActual = Mathf.MoveTowards(
            distanciaActual, distanciaObjetivo, velocidadZoom * Time.deltaTime);

        Pose vista = VistaDeSeguimiento(objetivo);
        transform.SetPositionAndRotation(vista.position, vista.rotation);
    }

    internal Pose VistaDeSeguimiento(Transform respaldo)
    {
        PrepararVista();
        Quaternion orientacion = Quaternion.Euler(inclinacion, giro, 0f);
        Transform blanco = objetivo != null ? objetivo : respaldo;
        Vector3 punto = blanco.position + Vector3.up * altura;
        return new Pose(punto - orientacion * Vector3.forward * distanciaActual, orientacion);
    }
}
