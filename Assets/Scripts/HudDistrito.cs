using System.Collections.Generic;
using UnityEngine;

internal static class HudDistrito
{
    internal static readonly Color Fondo = new Color32(12, 18, 35, 235);
    internal static readonly Color Texto = new Color32(230, 242, 252, 255);
    internal static readonly Color Secundario = new Color32(162, 182, 203, 255);
    private static readonly Dictionary<(int, TextAnchor, bool), GUIStyle> estilos
        = new Dictionary<(int, TextAnchor, bool), GUIStyle>();

    internal static void Caja(Rect rect, Color color)
    {
        Color anterior = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = anterior;
    }

    internal static void Escribir(Rect rect, string contenido, Color color, int tamano,
        TextAnchor posicion = TextAnchor.MiddleLeft, bool negrita = false)
    {
        var clave = (tamano, posicion, negrita);
        if (!estilos.TryGetValue(clave, out GUIStyle estilo))
        {
            estilo = new GUIStyle(GUI.skin.label)
            {
                alignment = posicion,
                fontSize = tamano,
                fontStyle = negrita ? FontStyle.Bold : FontStyle.Normal,
                padding = new RectOffset(),
                clipping = TextClipping.Clip
            };
            estilos.Add(clave, estilo);
        }

        estilo.normal.textColor = color;
        GUI.Label(rect, contenido, estilo);
    }

    internal static void Objetivo(string objetivo, int entregas, Color acento, float distancia)
    {
        float ancho = Mathf.Min(330f, Screen.width * 0.5f - 24f);
        var rect = new Rect(16f, 15f, ancho, 57f);
        Caja(rect, Fondo);
        Caja(new Rect(rect.x, rect.y, 3f, rect.height), acento);
        Escribir(new Rect(rect.x + 13f, rect.y + 5f, ancho - 22f, 23f), objetivo, Texto, 15,
            negrita: true);
        string progreso = $"Entregas {entregas}/{TurnoReparto.TotalEntregas}";
        string datos = distancia >= 0f ? $"{Mathf.CeilToInt(distancia)} m   ·   {progreso}" : progreso;
        Escribir(new Rect(rect.x + 13f, rect.y + 31f, ancho - 22f, 18f), datos, Secundario, 13);
    }

    internal static void ElegirRuta(TurnoReparto turno, DificultadRitmo modo)
    {
        const float separacion = 8f;
        float ancho = Mathf.Min(248f, (Screen.width - 32f - separacion) * 0.5f);
        float x = (Screen.width - separacion) * 0.5f - ancho;
        float y = Screen.height - 96f;
        OpcionRuta(new Rect(x, y, ancho, 58f), "1 · " + TurnoReparto.Atajo,
            $"~{Mathf.RoundToInt(turno.MetrosAtajo)} m · {Reloj(turno.TiempoLimite(true, modo))} de plazo",
            new Color32(255, 197, 100, 255));
        OpcionRuta(new Rect(x + ancho + separacion, y, ancho, 58f), "2 · " + TurnoReparto.Avenida,
            $"~{Mathf.RoundToInt(turno.MetrosAvenida)} m · {Reloj(turno.TiempoLimite(false, modo))} de plazo",
            new Color32(145, 193, 255, 255));
    }

    internal static string Reloj(int segundos)
    {
        return $"{segundos / 60:00}:{segundos % 60:00}";
    }

    internal static void PaqueteFragil(int integridad)
    {
        Color acento = integridad > 40 ? new Color32(255, 197, 100, 255) : new Color32(255, 112, 181, 255);
        var rect = new Rect(16f, 111f, Mathf.Min(241f, Screen.width * 0.46f), 51f);
        Caja(rect, Fondo);
        Escribir(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 59f, 23f), "Paquete frágil", Texto, 14, negrita: true);
        Escribir(new Rect(rect.xMax - 53f, rect.y + 4f, 43f, 23f), $"{integridad}%",
            acento, 14, TextAnchor.MiddleRight, true);
        Caja(new Rect(rect.x + 10f, rect.y + 35f, rect.width - 20f, 5f), new Color32(39, 52, 73, 255));
        Caja(new Rect(rect.x + 10f, rect.y + 35f, (rect.width - 20f) * integridad / 100f, 5f), acento);
    }

    internal static void Cronometro(TurnoReparto turno)
    {
        int segundos = Mathf.CeilToInt(Mathf.Max(0f, turno.LimiteUrgente - (float)turno.TiempoUrgente));
        Color acento = segundos > 10 ? new Color32(255, 197, 100, 255) : new Color32(255, 112, 181, 255);
        var rect = new Rect(16f, 111f, Mathf.Min(241f, Screen.width * 0.46f), 51f);
        Caja(rect, Fondo);
        Escribir(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 93f, 23f), "Última entrega", Texto, 14, negrita: true);
        Escribir(new Rect(rect.xMax - 83f, rect.y + 4f, 73f, 23f),
            turno.UrgenteATiempo ? Reloj(segundos) : "Vencido", acento, 16, TextAnchor.MiddleRight, true);
        Escribir(new Rect(rect.x + 10f, rect.y + 26f, rect.width - 20f, 20f),
            turno.UrgenteATiempo ? turno.RutaFinal : "Puedes completar la entrega", Secundario, 12);
    }

    private static void OpcionRuta(Rect rect, string nombre, string recorrido, Color acento)
    {
        Caja(rect, Fondo);
        Caja(new Rect(rect.x, rect.y, rect.width, 2f), acento);
        Escribir(new Rect(rect.x + 12f, rect.y + 6f, rect.width - 24f, 23f), nombre, acento, 15,
            negrita: true);
        Escribir(new Rect(rect.x + 12f, rect.y + 29f, rect.width - 24f, 21f), recorrido, Texto, 13);
    }

    internal static void AlertaRival(string rival, Color acento)
    {
        var rect = new Rect((Screen.width - 240f) * 0.5f, 108f, 240f, 31f);
        Caja(rect, Fondo);
        Caja(new Rect(rect.x, rect.y, 3f, rect.height), acento);
        Escribir(rect, $"{rival} te sigue", acento, 15, TextAnchor.MiddleCenter, true);
    }

    internal static void Bateria(float nivel, float metros)
    {
        Color acento = nivel <= 25f ? new Color32(255, 170, 93, 255)
            : new Color32(71, 236, 213, 255);
        float ancho = Mathf.Min(190f, Screen.width * 0.41f);
        float x = Screen.width - ancho - 16f;
        bool mostrarRecarga = nivel <= 65f && metros >= 0f;
        var rect = new Rect(x, 15f, ancho, mostrarRecarga ? 67f : 50f);
        Caja(rect, Fondo);
        Escribir(new Rect(x + 10f, 19f, ancho - 58f, 20f), "Batería", Texto, 14, negrita: true);
        Escribir(new Rect(x + ancho - 49f, 19f, 39f, 20f),
            $"{Mathf.CeilToInt(nivel)}%", acento, 14, TextAnchor.MiddleRight, true);
        Caja(new Rect(x + 10f, 45f, ancho - 20f, 6f), new Color32(39, 52, 73, 255));
        Caja(new Rect(x + 10f, 45f, (ancho - 20f) * nivel / 100f, 6f), acento);
        if (mostrarRecarga)
            Escribir(new Rect(x + 10f, 55f, ancho - 20f, 19f),
                $"Recarga a {Mathf.CeilToInt(metros)} m", Secundario, 12);
    }

    internal static void Pie(string instruccion, Color acento)
    {
        var rect = new Rect(Screen.width * 0.5f - 134f, Screen.height - 74f, 268f, 34f);
        Caja(rect, Fondo);
        Escribir(rect, instruccion, acento, 15, TextAnchor.MiddleCenter, true);
    }

    internal static void Aviso(string mensaje)
    {
        var rect = new Rect(Screen.width * 0.5f - 174f, Screen.height - 128f, 348f, 30f);
        Caja(rect, Fondo);
        Escribir(rect, mensaje, Texto, 14, TextAnchor.MiddleCenter, true);
    }

    internal static void Destino(Camera camara, Vector3 objetivo, string nombre, Color acento)
    {
        Vector3 proyeccion = camara.WorldToScreenPoint(objetivo + Vector3.up * 2.55f);
        Vector2 centro = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 punto = new Vector2(proyeccion.x, Screen.height - proyeccion.y);
        if (proyeccion.z < 0f)
        {
            punto = 2f * centro - punto;
            if ((punto - centro).sqrMagnitude < 4f)
                punto.y = Screen.height - 92f;
        }

        float ancho = Mathf.Max(74f, 18f + nombre.Length * 7f);
        float margen = ancho * 0.5f + 12f;
        float x = Mathf.Clamp(punto.x, margen, Screen.width - margen);
        float y = Mathf.Clamp(punto.y, 89f, Screen.height - 104f);
        var rect = new Rect(x - ancho * 0.5f, y - 10f, ancho, 23f);
        Caja(rect, Fondo);
        Caja(new Rect(rect.x, rect.y + rect.height - 2f, rect.width, 2f), acento);
        Escribir(rect, nombre, acento, 12, TextAnchor.MiddleCenter, true);
    }
}
