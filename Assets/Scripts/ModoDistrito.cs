using System;
using System.Collections.Generic;
using UnityEngine;

internal static class ModoDistrito
{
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
        int rivales = CantidadRivales(modo);
        switch (modo)
        {
            case DificultadRitmo.Medio: return $"{rivales} enemigos · Persecuciones más activas";
            case DificultadRitmo.Dificil: return $"{rivales} enemigos · Persecuciones rápidas";
            default: return $"{rivales} enemigos · Patrullas más lentas";
        }
    }

    internal static int CantidadRivales(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return 3;
            case DificultadRitmo.Dificil: return 4;
            default: return 2;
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

    internal static (int inicial, int maximo, float intervalo) Trafico(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return (5, 9, 6f);
            case DificultadRitmo.Dificil: return (7, 13, 3.5f);
            default: return (3, 6, 10f);
        }
    }

    internal static CancionRitmo SortearPista(List<CancionRitmo> disponibles, DificultadRitmo modo,
        ZonaRitmo zona)
    {
        var compatibles = disponibles.FindAll(pista => pista.ObtenerJugable(modo, zona) != null);
        if (compatibles.Count == 0)
            return null;

        CancionRitmo elegida = compatibles[UnityEngine.Random.Range(0, compatibles.Count)];
        string titulo = elegida.titulo.Trim();
        disponibles.RemoveAll(pista => pista.id == elegida.id
            || string.Equals(pista.titulo.Trim(), titulo, StringComparison.OrdinalIgnoreCase));
        return elegida;
    }
}
