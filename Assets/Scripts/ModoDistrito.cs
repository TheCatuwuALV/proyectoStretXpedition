using System;
using System.Collections.Generic;
using UnityEngine;

internal static class ModoDistrito
{
    internal const string RutaPistas = "RitmoBase/";

    [Serializable]
    private sealed class Repertorio
    {
        public List<CancionRitmo> pistas;
    }

    internal static string Nombre(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return "Medio";
            case DificultadRitmo.Dificil: return "Hardcore";
            default: return "Fácil";
        }
    }

    internal static string Descripcion(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return "Persecuciones y secuencias más activas";
            case DificultadRitmo.Dificil: return "Rivales rápidos y golpes de precisión";
            default: return "Patrullas lentas y notas más separadas";
        }
    }

    internal static float VelocidadRival(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return 1f;
            case DificultadRitmo.Dificil: return 1.37f;
            default: return 0.80f;
        }
    }

    internal static List<CancionRitmo> SortearCanciones()
    {
        TextAsset archivo = Resources.Load<TextAsset>(RutaPistas + "Catalogo");
        var repertorio = archivo != null ? JsonUtility.FromJson<Repertorio>(archivo.text) : null;
        var pistas = repertorio?.pistas ?? new List<CancionRitmo>();
        for (int i = pistas.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            CancionRitmo anterior = pistas[i];
            pistas[i] = pistas[j];
            pistas[j] = anterior;
        }
        return pistas;
    }
}
