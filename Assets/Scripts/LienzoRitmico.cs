using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LienzoRitmico : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    internal const float InicioPista = 58f;
    internal const float PistaAltura = 48f;
    internal const float Margen = 58f;

    private MapaRitmo mapa;
    private float[] onda;
    private float duracion;
    private float izquierda;
    private float ventana;
    private float cursor;
    private Action<float> moverCursor;
    private Action<NotaRitmo, int, float> editarNota;
    private Action<NotaRitmo> borrar;
    private NotaRitmo arrastrada;
    private bool navegando;

    internal void Configurar(MapaRitmo mod, float[] muestra, float largo, Action<float> navegar,
        Action<NotaRitmo, int, float> editar, Action<NotaRitmo> eliminar)
    {
        mapa = mod;
        onda = muestra;
        duracion = largo;
        moverCursor = navegar;
        editarNota = editar;
        borrar = eliminar;
        SetVerticesDirty();
    }

    internal void Vista(float a, float segundos, float reproduccion)
    {
        izquierda = a;
        ventana = Mathf.Max(0.001f, segundos);
        cursor = reproduccion;
        SetVerticesDirty();
    }

    private float X(float segundo)
    {
        return Margen + Mathf.Clamp01((segundo - izquierda) / ventana) * (rectTransform.rect.width - Margen);
    }

    protected override void OnPopulateMesh(VertexHelper malla)
    {
        malla.Clear();
        if (mapa == null || ventana <= 0f)
            return;

        Rect area = rectTransform.rect;
        float w = area.width;
        float h = area.height;
        var d = new MallaRitmo(malla, area);
        d.Cuadro(0, 0, w, h, InterfazRitmo.Panel);
        d.Cuadro(Margen, 0, w - Margen, InicioPista, new Color32(10, 24, 38, 255));

        for (int i = 0; i < 4; i++)
        {
            float y = InicioPista + i * PistaAltura;
            d.Cuadro(Margen, y, w - Margen, PistaAltura - 1, i % 2 == 0
                ? new Color32(18, 36, 54, 255) : new Color32(21, 43, 62, 255));
            d.Cuadro(7, y + 13, 4, 24, InterfazRitmo.Carriles[i]);
        }

        float inicio = X(mapa.inicio);
        float fin = X(mapa.fin);
        d.Cuadro(Margen, 0, inicio - Margen, h, new Color32(5, 10, 18, 150));
        d.Cuadro(fin, 0, w - fin, h, new Color32(5, 10, 18, 150));
        d.Cuadro(inicio, 0, fin - inicio, 3, InterfazRitmo.Cian);
        float paso = ventana <= 7f ? 0.5f : ventana <= 16f ? 1f : 2f;
        for (float s = Mathf.Ceil(izquierda / paso) * paso; s < izquierda + ventana; s += paso)
        {
            d.Cuadro(X(s), 0, 1, h, new Color32(103, 144, 172, 54));
        }

        if (onda != null && onda.Length > 0 && duracion > 0)
        {
            const int barras = 240;
            float ancho = (w - Margen) / barras;
            for (int i = 0; i < barras; i++)
            {
                float tiempo = izquierda + i * ventana / barras;
                int indice = Mathf.Clamp(Mathf.RoundToInt(tiempo / duracion * (onda.Length - 1)),
                    0, onda.Length - 1);
                float pico = 1f + Mathf.Sqrt(onda[indice]) * 21f;
                Color c = mapa.Contiene(tiempo) ? new Color32(97, 211, 226, 212)
                    : new Color32(92, 122, 149, 133);
                d.Cuadro(Margen + i * ancho, 28f - pico, Mathf.Max(1f, ancho - 1f), pico * 2f, c);
            }
        }

        foreach (var nota in mapa.notas)
        {
            if (nota.segundo < izquierda || nota.segundo > izquierda + ventana)
                continue;
            float x = X(nota.segundo);
            float y = InicioPista + nota.carril * PistaAltura + 8;
            Color color = InterfazRitmo.Carriles[nota.carril];
            if (!mapa.Contiene(nota.segundo))
                color.a = 0.36f;
            d.Cuadro(Mathf.Max(Margen, x - 4), y, 8, 31, color);
        }

        if (cursor >= izquierda && cursor <= izquierda + ventana)
        {
            d.Cuadro(X(cursor), 0, 2, h, InterfazRitmo.Lima);
            d.Cuadro(X(cursor) - 4, 0, 10, 6, InterfazRitmo.Lima);
        }
    }

    public void OnPointerDown(PointerEventData evento)
    {
        arrastrada = null;
        navegando = false;
        if (mapa == null || !Punto(evento, out float t, out int carril))
            return;

        if (carril < 0)
        {
            navegando = evento.button == PointerEventData.InputButton.Left;
            if (navegando)
                moverCursor(t);
            return;
        }

        float tolerancia = ventana * 10f / (rectTransform.rect.width - Margen);
        NotaRitmo cercana = null;
        foreach (var nota in mapa.notas)
        {
            float distancia = Mathf.Abs(t - nota.segundo);
            if (nota.carril == carril && distancia < tolerancia)
            {
                cercana = nota;
                tolerancia = distancia;
            }
        }

        if (evento.button == PointerEventData.InputButton.Right)
        {
            if (cercana != null)
                borrar(cercana);
            return;
        }

        if (evento.button != PointerEventData.InputButton.Left)
            return;
        if (cercana != null)
            arrastrada = cercana;
        else if (mapa.Contiene(t))
        {
            arrastrada = new NotaRitmo();
            editarNota(arrastrada, carril, t);
        }
    }

    public void OnDrag(PointerEventData evento)
    {
        if (!Punto(evento, out float t, out int carril))
            return;

        if (navegando)
            moverCursor(t);
        else if (arrastrada != null && mapa.Contiene(t))
            editarNota(arrastrada, carril >= 0 ? carril : arrastrada.carril, t);
    }

    public void OnPointerUp(PointerEventData evento)
    {
        arrastrada = null;
        navegando = false;
    }

    private bool Punto(PointerEventData evento, out float t, out int carril)
    {
        Rect r = rectTransform.rect;
        t = 0;
        carril = -1;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, evento.position,
            evento.pressEventCamera, out Vector2 p) || p.x - r.xMin < Margen)
            return false;

        float y = r.yMax - p.y;
        if (y >= InicioPista && y < InicioPista + PistaAltura * 4)
            carril = Mathf.FloorToInt((y - InicioPista) / PistaAltura);
        t = Mathf.Clamp(izquierda + (p.x - r.xMin - Margen) / (r.width - Margen) * ventana, 0, duracion);
        return true;
    }
}
