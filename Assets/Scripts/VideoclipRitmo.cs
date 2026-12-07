using System.Collections.Generic;
using UnityEngine;
using Paso = BailarinDelDuelo.Paso;

public sealed class VideoclipRitmo : MonoBehaviour
{
    private const int CapaSet = 2; // Ignore Raycast
    private const int MascaraSet = 1 << CapaSet;
    private static readonly Vector3[] Tomas =
    {
        new Vector3(-0.35f, 1.65f, 5.8f), new Vector3(3.65f, 1.45f, 4.6f),
        new Vector3(-3.25f, 0.82f, 4.8f), new Vector3(1.75f, 3.1f, 5.15f)
    };
    private static readonly float[] CamposDeVision = { 36f, 37f, 39f, 38f };

    private readonly List<Material> materiales = new List<Material>();
    private Camera camara;
    private BailarinDelDuelo bailarin;
    private List<float> cortes;
    private int[] ordenTomas;
    private Paso[] pasos;
    private bool policia;
    private float duracion;
    private Light contra;

    internal static VideoclipRitmo Crear(Transform escena, Camera camara, ZonaRitmo zona, MapaRitmo mapa)
    {
        var recursos = Resources.Load<RecursosVideoclipRitmo>("VideoclipRitmo");
        GameObject prefab = recursos != null ? recursos.Modelo(zona) : null;
        if (prefab == null || recursos.PaletaRivales == null)
            return null;

        var set = new GameObject("Set de videoclip");
        set.SetActive(false);
        set.transform.SetParent(escena, false);
        set.transform.localPosition = Vector3.up * 256f;
        var videoclip = set.AddComponent<VideoclipRitmo>();
        videoclip.Configurar(camara, zona, mapa, prefab, recursos.PaletaRivales);
        set.SetActive(true);
        return videoclip;
    }

    private void Configurar(Camera camara, ZonaRitmo zona, MapaRitmo mapa, GameObject prefab, Material paleta)
    {
        this.camara = camara;
        policia = zona == ZonaRitmo.Policia;
        duracion = mapa.fin - mapa.inicio;
        cortes = PrepararCortes(mapa);
        ordenTomas = new[] { 0, 1, 2, 3 };
        Barajar(ordenTomas);
        if (policia)
        {
            bool primeroPoseT = Random.Range(0, 2) == 0;
            Paso entrada = Random.Range(0, 2) == 0 ? Paso.Robot : Paso.Griddy;
            pasos = new[] { entrada, primeroPoseT ? Paso.PoseT : Paso.Cadera, Paso.Griddy,
                primeroPoseT ? Paso.Cadera : Paso.PoseT, Paso.Griddy };
        }
        else
        {
            pasos = new[] { Paso.Patas, Paso.Vuelta, Paso.Reverencia };
            Barajar(pasos);
        }

        Decorar(paleta.shader);
        var pivote = new GameObject("Posición del bailarín").transform;
        pivote.SetParent(transform, false);
        var modelo = Instantiate(prefab, pivote, false);
        modelo.name = policia ? "Policía del videoclip" : "Perro del videoclip";
        modelo.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var animador in modelo.GetComponentsInChildren<Animator>(true))
            animador.enabled = false;
        foreach (var collider in modelo.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var pieza in modelo.GetComponentsInChildren<Transform>(true))
            pieza.gameObject.layer = CapaSet;
        foreach (var piel in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            piel.sharedMaterial = paleta;
            piel.updateWhenOffscreen = true;
        }
        bailarin = new BailarinDelDuelo(pivote, modelo.transform, policia);

        camara.cullingMask = MascaraSet;
        camara.nearClipPlane = 0.15f;
        camara.farClipPlane = 45f;
        camara.backgroundColor = new Color32(11, 15, 34, 255);
        Actualizar(-PartidaRitmo.CuentaAtras);
    }

    internal void Actualizar(float tiempo)
    {
        bool entrada = tiempo < 0f;
        int indice = 0;
        if (!entrada)
        {
            int encontrado = cortes.BinarySearch(tiempo);
            indice = encontrado >= 0 ? encontrado : ~encontrado - 1;
        }
        float inicio = cortes[indice];
        float fin = indice + 1 < cortes.Count ? cortes[indice + 1] : duracion;
        float avance = entrada ? Mathf.Clamp01(1f + tiempo / PartidaRitmo.CuentaAtras)
            : Mathf.Clamp01((tiempo - inicio) / (fin - inicio));

        bailarin.Bailar(entrada ? Paso.Entrada : pasos[indice % pasos.Length], avance);
        int toma = entrada ? ordenTomas[ordenTomas.Length - 1] : ordenTomas[indice % ordenTomas.Length];
        Vector3 objetivo = Vector3.up * (policia ? 0.99f : 0.59f);
        Vector3 posicion = Vector3.Lerp(objetivo, Tomas[toma], policia ? 1f : 0.79f);
        float acercamiento = entrada ? Mathf.Lerp(1.1f, 1.03f, avance) : Mathf.Lerp(1.03f, 0.92f, avance);
        camara.transform.position = transform.TransformPoint(Vector3.LerpUnclamped(objetivo, posicion, acercamiento));
        camara.transform.LookAt(transform.TransformPoint(objetivo), Vector3.up);
        camara.fieldOfView = CamposDeVision[toma];
        contra.intensity = 2.3f + 0.45f * Mathf.Cos(avance * 8f * Mathf.PI);
    }

    private static List<float> PrepararCortes(MapaRitmo mapa)
    {
        var notas = new List<float>();
        var intervalos = new List<float>();
        foreach (var nota in mapa.notas)
        {
            if (!mapa.Contiene(nota.segundo))
                continue;
            float segundo = nota.segundo - mapa.inicio;
            if (notas.Count > 0)
            {
                float intervalo = segundo - notas[notas.Count - 1];
                if (intervalo < 0.075f)
                    continue;
                if (intervalo >= 0.18f && intervalo <= 0.9f)
                    intervalos.Add(intervalo < 0.31f ? intervalo * 2f : intervalo);
            }
            notas.Add(segundo);
        }

        intervalos.Sort();
        float pulso = intervalos.Count > 0 ? intervalos[intervalos.Count / 2] : 0.5f;
        // Mantiene legible cada plano y acerca el corte a una nota del tramo, si la hay.
        float lapso = Mathf.Clamp(5f * pulso, 2.15f, 3.15f);
        var marcas = new List<float> { 0f };
        float duracion = mapa.fin - mapa.inicio;
        int i = 0;
        for (float siguiente = lapso; siguiente + 1.35f < duracion; siguiente += lapso)
        {
            while (i < notas.Count && notas[i] < siguiente - 0.13f)
                i++;
            if (i < notas.Count && notas[i] <= siguiente + 0.24f && notas[i] + 1.35f < duracion)
                siguiente = notas[i];
            marcas.Add(siguiente);
        }
        return marcas;
    }

    private static void Barajar<T>(T[] items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private void Decorar(Shader shader)
    {
        var asfalto = Pintar(shader, new Color32(21, 29, 49, 255));
        var estructuras = Pintar(shader, new Color32(24, 37, 62, 255));
        var oscuro = Pintar(shader, new Color32(9, 16, 34, 255));
        var cian = Pintar(shader, new Color32(43, 222, 231, 255), 0.72f);
        var rosa = Pintar(shader, new Color32(230, 54, 128, 255), 0.73f);
        var ventanas = Pintar(shader, new Color32(91, 126, 172, 255), 0.24f);

        Pieza("Asfalto", PrimitiveType.Cube, new Vector3(0f, -0.43f, -3f), new Vector3(30f, 0.43f, 25f), asfalto);
        Pieza("Tarima", PrimitiveType.Cylinder, new Vector3(0f, -0.1f, 0f), new Vector3(5.4f, 0.115f, 5.4f), estructuras);
        Pieza("Borde de neón", PrimitiveType.Cylinder, new Vector3(0f, 0.013f, 0f), new Vector3(5.36f, 0.015f, 5.36f), cian);
        Pieza("Pista de baile", PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(5.25f, 0.02f, 5.25f), oscuro);

        for (int i = -3; i <= 3; i++)
        {
            float x = 3.15f * i;
            float alto = 5f + (i + 3) % 3 * 1.55f;
            float z = -8.5f - (i + 3) % 2 * 1.45f;
            Pieza("Fachada", PrimitiveType.Cube, new Vector3(x, alto * 0.5f, z), new Vector3(2.82f, alto, 3f), estructuras);
            for (int fila = 0; fila < 3; fila++)
                Pieza("Ventana", PrimitiveType.Cube, new Vector3(x, 1.35f + fila * 1.27f, z + 1.51f),
                    new Vector3(1.86f, 0.41f, 0.045f), ventanas);
            Pieza("Letrero vertical", PrimitiveType.Cube, new Vector3(x - 1.1f, 2.2f, z + 1.55f),
                new Vector3(0.09f, 2.73f, 0.065f), i % 2 == 0 ? rosa : cian);
        }

        for (int lado = -1; lado <= 1; lado += 2)
        {
            Pieza("Parlante", PrimitiveType.Cube, new Vector3(lado * 2.85f, 0.61f, -1.2f),
                new Vector3(0.84f, 1.63f, 0.75f), oscuro);
            for (int i = 0; i < 2; i++)
            {
                var cono = Pieza("Cono de audio", PrimitiveType.Cylinder, new Vector3(lado * 2.85f, 0.24f + i * 0.66f, -0.81f),
                    new Vector3(0.53f, 0.008f, 0.53f), lado < 0 ? cian : rosa);
                cono.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        var frontal = CrearLuz("Luz frontal", LightType.Directional, Vector3.zero, new Color32(214, 230, 255, 255), 1.15f);
        frontal.transform.localRotation = Quaternion.Euler(31f, 192f, 0f);
        CrearLuz("Relleno cian", LightType.Point, new Vector3(-2.5f, 1.65f, 2.7f), new Color32(98, 228, 255, 255), 1.85f);
        contra = CrearLuz("Contraluz rosa", LightType.Point, new Vector3(1.3f, 2.5f, -1.8f), new Color32(255, 94, 157, 255), 2.5f);
    }

    private Material Pintar(Shader shader, Color color, float emision = 0f)
    {
        var material = new Material(shader);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.26f);
        if (emision > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emision);
        }
        materiales.Add(material);
        return material;
    }

    private Transform Pieza(string nombre, PrimitiveType forma, Vector3 posicion, Vector3 escala, Material material)
    {
        var pieza = GameObject.CreatePrimitive(forma);
        pieza.name = nombre;
        pieza.layer = CapaSet;
        pieza.transform.SetParent(transform, false);
        pieza.transform.localPosition = posicion;
        pieza.transform.localScale = escala;
        pieza.GetComponent<Renderer>().sharedMaterial = material;
        var collider = pieza.GetComponent<Collider>();
        if (collider != null)
            collider.enabled = false;
        return pieza.transform;
    }

    private Light CrearLuz(string nombre, LightType tipo, Vector3 posicion, Color color, float intensidad)
    {
        var luz = new GameObject(nombre).AddComponent<Light>();
        luz.transform.SetParent(transform, false);
        luz.transform.localPosition = posicion;
        luz.type = tipo;
        luz.color = color;
        luz.intensity = intensidad;
        luz.range = 9f;
        luz.cullingMask = MascaraSet;
        return luz;
    }

    private void OnDestroy()
    {
        foreach (var material in materiales)
            Destroy(material);
    }
}
