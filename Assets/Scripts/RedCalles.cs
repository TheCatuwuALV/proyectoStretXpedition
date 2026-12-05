using System.Collections.Generic;
using UnityEngine;

internal sealed class RedCalles
{
    private const int CallesPorEje = 13;
    private const float PrimeraCalle = -44f;
    private const float DistanciaEntreNodos = 11f;
    private const float AlcanceDeConexion = 24f;
    private static readonly Vector3 AlturaColision = Vector3.up * 0.46f;

    private readonly List<Vector3> nodos = new List<Vector3>();
    private readonly List<int[]> conexiones = new List<int[]>();
    private readonly Transform rem;
    private readonly Transform scooter;
    private readonly float[] costos;
    private readonly int[] anteriores;
    private readonly bool[] visitados;
    private readonly RaycastHit[] contactos = new RaycastHit[12];

    internal RedCalles(DistritoMisiones distrito, Transform rem, Transform scooter)
    {
        this.rem = rem;
        this.scooter = scooter;

        var cruces = new int[CallesPorEje, CallesPorEje];
        for (int x = 0; x < CallesPorEje; x++)
        {
            for (int z = 0; z < CallesPorEje; z++)
            {
                cruces[x, z] = -1;
                if (x % 2 != 0 && z % 2 != 0)
                    continue;

                var punto = new Vector3(PrimeraCalle + x * DistanciaEntreNodos,
                    0f, PrimeraCalle + z * DistanciaEntreNodos);
                if (distrito.BuscarApoyo(punto, out Vector3 suelo))
                {
                    cruces[x, z] = nodos.Count;
                    nodos.Add(suelo);
                }
            }
        }

        for (int x = 0; x < CallesPorEje; x++)
        {
            for (int z = 0; z < CallesPorEje; z++)
            {
                int indice = cruces[x, z];
                if (indice < 0)
                    continue;

                var vecinos = new List<int>(4);
                Conectar(x - 1, z, indice, cruces, vecinos);
                Conectar(x + 1, z, indice, cruces, vecinos);
                Conectar(x, z - 1, indice, cruces, vecinos);
                Conectar(x, z + 1, indice, cruces, vecinos);
                conexiones.Add(vecinos.ToArray());
            }
        }

        costos = new float[nodos.Count];
        anteriores = new int[nodos.Count];
        visitados = new bool[nodos.Count];
    }

    private void Conectar(int x, int z, int origen, int[,] cruces, List<int> vecinos)
    {
        if (x < 0 || x >= CallesPorEje || z < 0 || z >= CallesPorEje)
            return;

        int destino = cruces[x, z];
        if (destino >= 0 && PasoLibre(nodos[origen], nodos[destino]))
            vecinos.Add(destino);
    }

    internal IEnumerable<(Vector3 desde, Vector3 hasta)> Tramos
    {
        get
        {
            for (int i = 0; i < nodos.Count; i++)
            {
                foreach (int vecino in conexiones[i])
                {
                    if (vecino > i)
                        yield return (nodos[i], nodos[vecino]);
                }
            }
        }
    }

    internal bool PasoLibre(Vector3 desde, Vector3 hasta)
    {
        Vector3 avance = hasta - desde;
        float distancia = avance.magnitude;
        if (distancia < 0.001f)
            return true;

        Vector3 origen = desde + AlturaColision;
        Vector3 direccion = avance / distancia;
        const float radio = 0.22f;
        int cantidad = Physics.SphereCastNonAlloc(origen, radio, direccion, contactos, distancia,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit[] impactos = contactos;
        if (cantidad == contactos.Length)
        {
            impactos = Physics.SphereCastAll(origen, radio, direccion, distancia,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            cantidad = impactos.Length;
        }
        for (int i = 0; i < cantidad; i++)
        {
            Transform objeto = impactos[i].collider.transform;
            if (!objeto.IsChildOf(rem) && (scooter == null || !objeto.IsChildOf(scooter)))
                return false;
        }
        return true;
    }

    internal Vector3 ElegirPatrulla(Vector3 origen, Vector3 anterior)
    {
        int elegido = -1;
        int candidatos = 0;
        for (int i = 0; i < nodos.Count; i++)
        {
            Vector3 punto = nodos[i];
            float distancia = (punto - origen).sqrMagnitude;
            if (conexiones[i].Length == 0 || distancia < 28f * 28f || distancia > 78f * 78f
                || (punto - anterior).sqrMagnitude < 18f * 18f)
                continue;

            if (Random.Range(0, ++candidatos) == 0)
                elegido = i;
        }

        return elegido >= 0 ? nodos[elegido] : origen;
    }

    internal void BuscarRuta(Vector3 origen, Vector3 meta, List<Vector3> ruta)
    {
        ruta.Clear();
        if (PasoLibre(origen, meta))
        {
            ruta.Add(meta);
            return;
        }

        int destino = NodoDeDestino(meta);
        if (destino < 0)
            return;

        for (int i = 0; i < nodos.Count; i++)
        {
            float distancia = Vector3.Distance(origen, nodos[i]);
            costos[i] = distancia <= AlcanceDeConexion && PasoLibre(origen, nodos[i])
                ? distancia : float.PositiveInfinity;
            anteriores[i] = -1;
            visitados[i] = false;
        }

        // A* sobre cruces y tramos de calle. El origen puede conectarse a varios tramos visibles.
        for (int i = 0; i < nodos.Count; i++)
        {
            int actual = SiguienteNodo(destino);
            if (actual < 0)
                return;
            if (actual == destino)
                break;

            visitados[actual] = true;
            foreach (int vecino in conexiones[actual])
            {
                float costo = costos[actual] + Vector3.Distance(nodos[actual], nodos[vecino]);
                if (costo < costos[vecino])
                {
                    costos[vecino] = costo;
                    anteriores[vecino] = actual;
                }
            }
        }

        for (int i = destino; i >= 0; i = anteriores[i])
            ruta.Add(nodos[i]);
        ruta.Reverse();
        if (PasoLibre(nodos[destino], meta))
            ruta.Add(meta);
    }

    private int NodoDeDestino(Vector3 meta)
    {
        int cercano = -1;
        int visible = -1;
        float distanciaCercana = float.PositiveInfinity;
        float distanciaVisible = AlcanceDeConexion * AlcanceDeConexion;
        for (int i = 0; i < nodos.Count; i++)
        {
            float distancia = (nodos[i] - meta).sqrMagnitude;
            if (distancia < distanciaCercana)
            {
                cercano = i;
                distanciaCercana = distancia;
            }
            if (distancia < distanciaVisible && PasoLibre(nodos[i], meta))
            {
                visible = i;
                distanciaVisible = distancia;
            }
        }
        return visible >= 0 ? visible : cercano;
    }

    private int SiguienteNodo(int destino)
    {
        int mejor = -1;
        float costoMenor = float.PositiveInfinity;
        for (int i = 0; i < nodos.Count; i++)
        {
            float costo = costos[i] + Vector3.Distance(nodos[i], nodos[destino]);
            if (!visitados[i] && costo < costoMenor)
            {
                costoMenor = costo;
                mejor = i;
            }
        }
        return mejor;
    }
}
