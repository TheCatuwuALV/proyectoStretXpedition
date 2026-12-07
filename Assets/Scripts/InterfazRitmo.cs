using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

internal sealed class InterfazRitmo
{
    internal static readonly Color Fondo = new Color32(8, 13, 23, 255);
    internal static readonly Color Panel = new Color32(15, 25, 40, 255);
    internal static readonly Color Borde = new Color32(39, 60, 81, 255);
    internal static readonly Color Texto = new Color32(235, 249, 254, 255);
    internal static readonly Color Gris = new Color32(151, 181, 203, 255);
    internal static readonly Color Cian = new Color32(81, 248, 227, 255);
    internal static readonly Color Lima = new Color32(214, 255, 131, 255);
    internal static readonly Color Rosa = new Color32(255, 113, 163, 255);
    internal static readonly Color[] Carriles =
    {
        Cian, new Color32(117, 180, 255, 255), new Color32(189, 148, 255, 255), Rosa
    };
    internal static readonly string[] Teclas = { "G", "H", "K", "L" };

    private readonly Font fuente;
    private readonly RectTransform raiz;
    private RectTransform pagina;
    private Action accionPendiente;

    public void ProcesarAccion()
    {
        Action accion = accionPendiente;
        accionPendiente = null;
        accion?.Invoke();
    }

    public InterfazRitmo(Transform escenario)
    {
        fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (EventSystem.current == null)
        {
            var entrada = new GameObject("Entrada del estudio");
            entrada.SetActive(false);
            entrada.transform.SetParent(escenario, false);
            var eventos = entrada.AddComponent<EventSystem>();
            eventos.sendNavigationEvents = false;
#if ENABLE_INPUT_SYSTEM
            var modulo = entrada.AddComponent<InputSystemUIInputModule>();
            if (modulo.actionsAsset == null)
                modulo.AssignDefaultActions();
#else
            entrada.AddComponent<StandaloneInputModule>();
#endif
            entrada.SetActive(true);
        }

        var obj = new GameObject("Interfaz de ritmo", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        obj.transform.SetParent(escenario, false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var escala = obj.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        escala.referenceResolution = new Vector2(1280, 720);

        var rect = new GameObject("Contenido", typeof(RectTransform));
        raiz = rect.GetComponent<RectTransform>();
        raiz.SetParent(obj.transform, false);
        raiz.anchorMin = raiz.anchorMax = raiz.pivot = new Vector2(0.5f, 0.5f);
        raiz.sizeDelta = new Vector2(1280, 720);
        raiz.anchoredPosition = Vector2.zero;
    }

    public void Pantalla(string seccion, string titulo, string subtitulo, Action cerrar, bool mostrarVideoclip = false)
    {
        AbrirPagina();
        if (mostrarVideoclip)
        {
            Caja("Velo del videoclip", 0, 0, 1280, 720, new Color32(7, 12, 29, 48));
            Caja("Fondo de cabecera", 0, 0, 1280, 156, new Color32(7, 12, 29, 216));
            Caja("Fondo del progreso", 0, 617, 1280, 103, new Color32(7, 12, 29, 202));
        }
        else
        {
            var imagen = Grafico<FondoRitmo>("Fondo", 0, 0, 1280, 720);
            imagen.raycastTarget = false;
        }
        Caja("Identificador", 42, 29, 7, 19, Cian);
        Etiqueta("STREETXPEDITION   /   " + seccion, 61, 23, 720, 27, 15, Cian, FontStyle.Bold);
        Etiqueta(titulo, 42, 53, 1045, 63, 45, Texto, FontStyle.Bold);
        Etiqueta(subtitulo, 44, 119, 1120, 26, 17, Gris);
        Caja("Separador", 42, 155, 1196, 1, Borde);
        if (cerrar != null)
            Boton("Volver al barrio", 1054, 25, 184, 39, cerrar);
    }

    public void AbrirPagina()
    {
        if (pagina != null)
        {
            var eventos = EventSystem.current;
            var foco = eventos != null ? eventos.currentSelectedGameObject : null;
            if (foco != null && foco.transform.IsChildOf(pagina))
                eventos.SetSelectedGameObject(null);

            foreach (var grafico in pagina.GetComponentsInChildren<Graphic>(true))
                grafico.raycastTarget = false;
            pagina.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(pagina.gameObject);
        }
        pagina = Rect(raiz, "Pantalla", 0, 0, 1280, 720);
    }

    internal static RectTransform Rect(Transform padre, string nombre,
        float x, float y, float ancho, float alto)
    {
        var obj = new GameObject(nombre, typeof(RectTransform));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(padre, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(ancho, alto);
        return rect;
    }

    public T Grafico<T>(string nombre, float x, float y, float ancho, float alto) where T : Graphic
    {
        var obj = Rect(pagina, nombre, x, y, ancho, alto).gameObject;
        obj.AddComponent<CanvasRenderer>();
        return obj.AddComponent<T>();
    }

    public Image Caja(string nombre, float x, float y, float ancho, float alto, Color color)
    {
        var caja = Grafico<Image>(nombre, x, y, ancho, alto);
        caja.color = color;
        caja.raycastTarget = false;
        return caja;
    }

    private Text TextoEn(Transform padre, string contenido, float x, float y, float ancho, float alto,
        int tamano, Color color, FontStyle estilo, TextAnchor alineacion)
    {
        var txt = Rect(padre, contenido, x, y, ancho, alto).gameObject.AddComponent<Text>();
        txt.font = fuente;
        txt.text = contenido;
        txt.fontSize = tamano;
        txt.fontStyle = estilo;
        txt.color = color;
        txt.alignment = alineacion;
        txt.supportRichText = false;
        txt.raycastTarget = false;
        return txt;
    }

    public Text Etiqueta(string contenido, float x, float y, float ancho, float alto, int tamano,
        Color color, FontStyle estilo = FontStyle.Normal, TextAnchor ancla = TextAnchor.MiddleLeft)
    {
        return TextoEn(pagina, contenido, x, y, ancho, alto, tamano, color, estilo, ancla);
    }

    public Button Boton(string contenido, float x, float y, float ancho, float alto,
        Action accion, bool principal = false, Color? acento = null)
    {
        var rect = Rect(pagina, contenido, x, y, ancho, alto);
        var imagen = rect.gameObject.AddComponent<Image>();
        var boton = rect.gameObject.AddComponent<Button>();
        boton.targetGraphic = imagen;
        boton.navigation = new Navigation { mode = Navigation.Mode.None };
        var colores = boton.colors;
        colores.normalColor = principal ? acento ?? Cian : new Color32(24, 40, 59, 255);
        colores.highlightedColor = principal ? acento.HasValue
            ? Color.Lerp(acento.Value, Color.white, 0.26f) : Lima : new Color32(45, 71, 95, 255);
        colores.pressedColor = new Color32(126, 190, 208, 255);
        colores.selectedColor = colores.normalColor;
        colores.disabledColor = new Color32(29, 38, 50, 255);
        boton.colors = colores;
        var colorTexto = principal && accion != null ? Fondo : Texto;
        TextoEn(rect, contenido, 10, 0, ancho - 20, alto, 16, colorTexto,
            FontStyle.Bold, TextAnchor.MiddleCenter);
        boton.interactable = accion != null;
        if (accion != null)
            boton.onClick.AddListener(() => accionPendiente = accion);
        return boton;
    }

    public InputField Campo(string valor, float x, float y, float ancho, Action<string> validar)
    {
        var rect = Rect(pagina, "Campo", x, y, ancho, 36);
        var imagen = rect.gameObject.AddComponent<Image>();
        imagen.color = new Color32(24, 39, 57, 255);
        var campo = rect.gameObject.AddComponent<InputField>();
        campo.targetGraphic = imagen;
        campo.textComponent = TextoEn(rect, "", 10, 0, ancho - 20, 36, 17, Texto,
            FontStyle.Normal, TextAnchor.MiddleLeft);
        campo.text = valor;
        campo.lineType = InputField.LineType.SingleLine;
        campo.navigation = new Navigation { mode = Navigation.Mode.None };
        if (validar != null)
            campo.onEndEdit.AddListener(v => validar(v));
        return campo;
    }

    public Slider Barra(float x, float y, float ancho, Action<float> cambio)
    {
        var rect = Rect(pagina, "Posición del audio", x, y, ancho, 25);
        var barra = rect.gameObject.AddComponent<Slider>();
        var fondo = Rect(rect, "Eje", 0, 9, ancho, 6).gameObject.AddComponent<Image>();
        fondo.color = Borde;
        var guia = Rect(rect, "Guía", 0, 0, ancho, 25);
        var click = guia.gameObject.AddComponent<Image>();
        click.color = Color.clear;
        var cursor = Rect(guia, "Cursor", 0, 3, 12, 19).gameObject.AddComponent<Image>();
        cursor.rectTransform.pivot = new Vector2(0.5f, 1f);
        cursor.color = Cian;
        barra.handleRect = cursor.rectTransform;
        barra.targetGraphic = cursor;
        barra.navigation = new Navigation { mode = Navigation.Mode.None };
        barra.onValueChanged.AddListener(v => cambio(v));
        return barra;
    }
}
