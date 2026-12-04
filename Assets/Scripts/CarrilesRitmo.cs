using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class CarrilesRitmo : MonoBehaviour
{
    private const float Antelacion = 1.75f;
    private static readonly Color ReceptorBase = new Color32(27, 59, 87, 255);

    private readonly Image[] receptores = new Image[4];
    private readonly List<Image> bloques = new List<Image>();
    private List<NotaRitmo> notas;
    private bool[] resueltas;
    private RectTransform raiz;
    private Texture2D pista;
    private float ancho;
    private float golpe;

    internal void Configurar(List<NotaRitmo> carta, bool[] resultado)
    {
        notas = carta;
        resueltas = resultado;
        var fondo = GetComponent<RawImage>();
        raiz = fondo.rectTransform;
        ancho = raiz.rect.width;
        golpe = raiz.rect.height - 41f;
        pista = DibujarPista(raiz.rect.height);
        fondo.texture = pista;

        float mitad = ancho * 0.49f;
        float anchoCarril = mitad / 2f;
        for (int carril = 0; carril < receptores.Length; carril++)
        {
            float x = ancho * 0.5f - mitad + carril * anchoCarril;
            CrearImagen("Línea " + InterfazRitmo.Teclas[carril], x + 5, golpe, anchoCarril - 10, 4,
                InterfazRitmo.Carriles[carril]);
            receptores[carril] = CrearImagen("Receptor " + InterfazRitmo.Teclas[carril],
                x + 6, golpe + 8, anchoCarril - 12, 31, ReceptorBase);
        }
    }

    internal void Posicion(float tiempo, int pulso, float brillo)
    {
        for (int i = 0; i < receptores.Length; i++)
        {
            receptores[i].color = i == pulso
                ? Color.Lerp(ReceptorBase, InterfazRitmo.Carriles[i], brillo * 0.74f)
                : ReceptorBase;
        }

        int visibles = 0;
        for (int i = 0; i < notas.Count; i++)
        {
            NotaRitmo nota = notas[i];
            float distancia = (nota.segundo - tiempo) / Antelacion;
            if (resueltas[i] || distancia < -0.07f || distancia > 1f)
                continue;

            float y = golpe * (1f - distancia);
            float extension = Mathf.Lerp(0.23f, 0.49f, y / golpe) * ancho;
            float centro = ancho * 0.5f + (nota.carril - 1.5f) * extension * 0.5f;
            float anchoNota = extension * 0.39f;
            float altoNota = Mathf.Lerp(22f, 9f, Mathf.Clamp01(distancia));
            Image bloque = Bloque(visibles++);
            bloque.color = InterfazRitmo.Carriles[nota.carril];
            bloque.rectTransform.anchoredPosition = new Vector2(centro - anchoNota * 0.5f,
                -y + altoNota * 0.5f);
            bloque.rectTransform.sizeDelta = new Vector2(anchoNota, altoNota);
            if (!bloque.gameObject.activeSelf)
                bloque.gameObject.SetActive(true);
        }

        for (int i = visibles; i < bloques.Count; i++)
        {
            if (bloques[i].gameObject.activeSelf)
                bloques[i].gameObject.SetActive(false);
        }
    }

    private Image Bloque(int indice)
    {
        if (indice < bloques.Count)
            return bloques[indice];

        var bloque = CrearImagen("Nota", 0, 0, 0, 0, Color.white);
        var reflejo = new GameObject("Reflejo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        reflejo.rectTransform.SetParent(bloque.rectTransform, false);
        reflejo.rectTransform.anchorMin = new Vector2(0.10f, 0.68f);
        reflejo.rectTransform.anchorMax = new Vector2(0.90f, 0.80f);
        reflejo.rectTransform.offsetMin = reflejo.rectTransform.offsetMax = Vector2.zero;
        reflejo.color = new Color32(255, 255, 255, 212);
        reflejo.raycastTarget = false;
        bloques.Add(bloque);
        return bloque;
    }

    private Image CrearImagen(string nombre, float x, float y, float w, float h, Color color)
    {
        var imagen = InterfazRitmo.Rect(raiz, nombre, x, y, w, h).gameObject.AddComponent<Image>();
        imagen.color = color;
        imagen.raycastTarget = false;
        return imagen;
    }

    private Texture2D DibujarPista(float alto)
    {
        const int columnas = 560;
        const int filas = 350;
        var textura = new Texture2D(columnas, filas, TextureFormat.RGBA32, false)
        {
            name = "Carriles en perspectiva",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixeles = new Color32[columnas * filas];
        var superior = new Color32(19, 39, 63, 255);
        var inferior = new Color32(35, 67, 97, 255);
        var divisor = new Color32(105, 161, 192, 224);

        for (int fila = 0; fila < filas; fila++)
        {
            float y = (1f - (fila + 0.5f) / filas) * alto;
            if (y > golpe)
                continue;

            float tramo = y / golpe;
            float medio = Mathf.Lerp(0.23f, 0.49f, tramo);
            float izquierda = 0.5f - medio;
            float paso = medio * 0.5f;
            bool linea = false;
            for (int marca = 1; marca <= 8; marca++)
                linea |= Mathf.Abs(tramo - marca * marca / 81f) < 0.0025f;

            Color baseFila = Color.Lerp(superior, inferior, tramo);
            for (int columna = 0; columna < columnas; columna++)
            {
                float lane = ((columna + 0.5f) / columnas - izquierda) / paso;
                if (lane < 0f || lane >= 4f)
                    continue;

                Color32 color = Mathf.Abs(lane - Mathf.Round(lane)) < 0.015f
                    ? divisor : (Color32)Color.Lerp(baseFila, divisor, linea ? 0.24f : 0f);
                pixeles[fila * columnas + columna] = color;
            }
        }

        textura.SetPixels32(pixeles);
        textura.Apply(false, true);
        return textura;
    }

    private void OnDestroy()
    {
        if (pista != null)
            Destroy(pista);
    }
}
