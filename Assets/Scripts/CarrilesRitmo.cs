using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CarrilesRitmo
{
    private const float Antelacion = 1.75f;
    private const float Centro = 640f;
    private const float Arriba = 175f;
    private const float LineaDeGolpe = 572f;
    private const float MitadArriba = 161f;
    private const float MitadAbajo = 343f;
    private static readonly Color ReceptorBase = new Color32(30, 62, 90, 255);

    private readonly InterfazRitmo ui;
    private readonly List<NotaRitmo> notas;
    private readonly bool[] resueltas;
    private readonly Image[] receptores = new Image[4];
    private readonly List<Image> bloques = new List<Image>();

    internal CarrilesRitmo(InterfazRitmo ui, List<NotaRitmo> notas, bool[] resueltas, bool mostrarVideoclip)
    {
        this.ui = ui;
        this.notas = notas;
        this.resueltas = resueltas;
        DibujarPista(mostrarVideoclip);
    }

    internal static float CentroDeReceptor(int carril)
    {
        return Centro + (carril - 1.5f) * MitadAbajo * 0.5f;
    }

    private void DibujarPista(bool mostrarVideoclip)
    {
        // Las piezas comparten el mismo RectTransform de pantalla que el marcador.
        const int filas = 24;
        float altura = (LineaDeGolpe - Arriba) / filas;
        var tonoAlto = new Color32(24, 54, 81, 255);
        var tonoBajo = new Color32(42, 84, 117, 255);

        for (int fila = 0; fila < filas; fila++)
        {
            float mitad = Mathf.Lerp(MitadArriba, MitadAbajo, (fila + 0.5f) / filas);
            float anchoCarril = mitad * 0.5f;
            for (int c = 0; c < receptores.Length; c++)
            {
                float x = Centro - mitad + c * anchoCarril;
                Color color = Color.Lerp(tonoAlto, tonoBajo, (float)fila / (filas - 1));
                if (c % 2 == 1)
                    color = Color.Lerp(color, InterfazRitmo.Fondo, 0.18f);
                if (mostrarVideoclip)
                    color.a = Mathf.Lerp(0.28f, 0.47f, (float)fila / (filas - 1));
                ui.Caja("Pista " + InterfazRitmo.Teclas[c], x + 1.5f, Arriba + fila * altura,
                    anchoCarril - 3f, altura + 0.4f, color);
            }
        }

        for (int i = 1; i < 7; i++)
        {
            float t = i * i / 49f;
            float mitad = Mathf.Lerp(MitadArriba, MitadAbajo, t);
            float y = Mathf.Lerp(Arriba, LineaDeGolpe, t);
            ui.Caja("Guía", Centro - mitad, y, mitad * 2f, 1.5f,
                new Color32(116, 174, 210, 152));
        }

        for (int c = 0; c < receptores.Length; c++)
        {
            float centro = CentroDeReceptor(c);
            float ancho = MitadAbajo * 0.5f - 12f;
            ui.Caja("Golpe " + InterfazRitmo.Teclas[c], centro - ancho * 0.5f, LineaDeGolpe,
                ancho, 4f, InterfazRitmo.Carriles[c]);
            receptores[c] = ui.Caja("Receptor " + InterfazRitmo.Teclas[c], centro - ancho * 0.5f,
                LineaDeGolpe + 8f, ancho, 31f, ReceptorBase);
        }
    }

    internal void Posicion(float tiempo, int pulso, float brillo)
    {
        for (int c = 0; c < receptores.Length; c++)
        {
            receptores[c].color = c == pulso
                ? Color.Lerp(ReceptorBase, InterfazRitmo.Carriles[c], brillo * 0.74f)
                : ReceptorBase;
        }

        int visibles = 0;
        for (int i = 0; i < notas.Count; i++)
        {
            NotaRitmo nota = notas[i];
            float distancia = (nota.segundo - tiempo) / Antelacion;
            if (resueltas[i] || distancia < -0.07f || distancia > 1f)
                continue;

            float avance = 1f - distancia;
            float y = Mathf.LerpUnclamped(Arriba, LineaDeGolpe, avance);
            float mitad = Mathf.Lerp(MitadArriba, MitadAbajo, avance);
            float centroNota = Centro + (nota.carril - 1.5f) * mitad * 0.5f;
            float ancho = mitad * 0.39f;
            float alto = Mathf.Lerp(22f, 10f, Mathf.Clamp01(distancia));
            float x = centroNota - ancho * 0.5f;
            float techo = y - alto * 0.5f;
            Color color = InterfazRitmo.Carriles[nota.carril];

            if (visibles == bloques.Count)
                bloques.Add(ui.Caja("Nota de ritmo", x, techo, ancho, alto, color));

            Image bloque = bloques[visibles++];
            bloque.rectTransform.anchoredPosition = new Vector2(x, -techo);
            bloque.rectTransform.sizeDelta = new Vector2(ancho, alto);
            bloque.color = color;
            if (!bloque.gameObject.activeSelf)
                bloque.gameObject.SetActive(true);
        }

        for (int i = visibles; i < bloques.Count; i++)
        {
            if (bloques[i].gameObject.activeSelf)
                bloques[i].gameObject.SetActive(false);
        }
    }
}
