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
        switch (modo)
        {
            case DificultadRitmo.Medio: return "2 enemigos · Persecuciones más activas";
            case DificultadRitmo.Dificil: return "3 enemigos · Persecuciones rápidas";
            default: return "1 enemigo · Patrulla más lenta";
        }
    }

    internal static int CantidadRivales(DificultadRitmo modo)
    {
        switch (modo)
        {
            case DificultadRitmo.Medio: return 2;
            case DificultadRitmo.Dificil: return 3;
            default: return 1;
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

    internal static CancionRitmo SortearPista(List<CancionRitmo> repertorio, DificultadRitmo modo,
        ZonaRitmo zona, HashSet<string> asignadas)
    {
        var compatibles = repertorio.FindAll(pista => pista.ObtenerJugable(modo, zona) != null);
        var libres = compatibles.FindAll(pista => !asignadas.Contains(pista.id));
        var candidatas = libres.Count > 0 ? libres : compatibles;
        if (candidatas.Count == 0)
            return null;

        CancionRitmo elegida = candidatas[Random.Range(0, candidatas.Count)];
        asignadas.Add(elegida.id);
        return elegida;
    }
}
