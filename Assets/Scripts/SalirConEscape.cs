#if UNITY_EDITOR || UNITY_STANDALONE
using System;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class SalirConEscape : MonoBehaviour
{
    private const int SegundosParaSalir = 5;
    private static readonly string Instruccion = $"Mantén Esc {SegundosParaSalir} s para salir";
    private static readonly Color Cian = new Color32(81, 248, 227, 255);
    private static readonly Color Rosa = new Color32(255, 113, 163, 255);

    private double? inicioPulsacion;
    private int segundosMostrados = -1;
    private Text aviso;
    private Image barra;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Instalar()
    {
        var controlador = new GameObject(nameof(SalirConEscape),
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(controlador);
        controlador.AddComponent<SalirConEscape>();
    }

    private void Awake()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;

        var escala = GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        escala.referenceResolution = new Vector2(1280f, 720f);

        var tarjeta = CrearRect(transform, "Aviso de salida");
        tarjeta.anchorMin = tarjeta.anchorMax = tarjeta.pivot = new Vector2(0.5f, 1f);
        tarjeta.anchoredPosition = new Vector2(0f, -14f);
        tarjeta.sizeDelta = new Vector2(276f, 40f);
        var fondo = tarjeta.gameObject.AddComponent<Image>();
        fondo.color = new Color32(8, 13, 23, 246);
        fondo.raycastTarget = false;

        var texto = CrearRect(tarjeta, "Esc");
        texto.anchorMin = Vector2.zero;
        texto.anchorMax = Vector2.one;
        texto.offsetMin = new Vector2(10f, 3f);
        texto.offsetMax = new Vector2(-10f, 0f);
        aviso = texto.gameObject.AddComponent<Text>();
        aviso.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        aviso.fontSize = 17;
        aviso.fontStyle = FontStyle.Bold;
        aviso.alignment = TextAnchor.MiddleCenter;
        aviso.text = Instruccion;
        aviso.color = Color.white;
        aviso.raycastTarget = false;

        CrearFranja(tarjeta, "Fondo de la barra").color = new Color32(39, 60, 81, 255);
        barra = CrearFranja(tarjeta, "Tiempo restante");
        barra.color = Cian;
    }

    private static RectTransform CrearRect(Transform padre, string nombre)
    {
        var objeto = new GameObject(nombre, typeof(RectTransform));
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(padre, false);
        return rect;
    }

    private static Image CrearFranja(Transform padre, string nombre)
    {
        var rect = CrearRect(padre, nombre);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(1f, 0f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = new Vector2(0f, 3f);
        var imagen = rect.gameObject.AddComponent<Image>();
        imagen.raycastTarget = false;
        return imagen;
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var escape = Keyboard.current?.escapeKey;
        bool sostenida = escape?.isPressed == true;
        bool liberada = escape?.wasReleasedThisFrame == true;
#else
        bool sostenida = Input.GetKey(KeyCode.Escape);
        bool liberada = Input.GetKeyUp(KeyCode.Escape);
#endif
        if (!sostenida || !Application.isFocused)
        {
            RestablecerAviso();
            return;
        }

        // El menú, el estudio y los duelos pueden detener el tiempo de la partida.
        double ahora = Time.realtimeSinceStartupAsDouble;
        if (!inicioPulsacion.HasValue || liberada)
            inicioPulsacion = ahora;

        double restante = Math.Max(0.0, SegundosParaSalir - (ahora - inicioPulsacion.Value));
        MostrarCuenta(restante);
        if (restante > 0.0)
            return;

        inicioPulsacion = null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnApplicationFocus(bool enfocada)
    {
        if (!enfocada)
            RestablecerAviso();
    }

    private void MostrarCuenta(double restante)
    {
        int segundos = (int)Math.Ceiling(restante);
        if (segundos != segundosMostrados)
        {
            segundosMostrados = segundos;
            aviso.text = $"Cerrando en {segundos} s";
            aviso.color = Rosa;
            barra.color = Rosa;
        }

        barra.rectTransform.anchorMax = new Vector2((float)(restante / SegundosParaSalir), 0f);
    }

    private void RestablecerAviso()
    {
        inicioPulsacion = null;
        if (segundosMostrados < 0)
            return;

        segundosMostrados = -1;
        aviso.text = Instruccion;
        aviso.color = Color.white;
        barra.color = Cian;
        barra.rectTransform.anchorMax = new Vector2(1f, 0f);
    }
}
#endif
