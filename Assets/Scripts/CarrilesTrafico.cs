using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class CarrilesTrafico
{
    private const float SeparacionCarril = 1f;
    private const float EntradaCruce = 2f;

    internal sealed class Tramo
    {
        private const int Divisiones = 12;
        private readonly Vector3 controlEntrada;
        private readonly Vector3 controlSalida;
        private readonly float[] distancias = new float[Divisiones + 1];

        internal readonly Vector3 Inicio;
        internal readonly Vector3 Final;
        internal readonly List<Tramo> Siguientes = new List<Tramo>(3);
        internal readonly Vector3? Cruce;
        internal readonly bool EsCurva;
        internal float Longitud => distancias[Divisiones];

        internal Tramo(Vector3 inicio, Vector3 final, Vector3 entrada, Vector3 salida,
            Vector3? cruce = null)
        {
            Inicio = inicio;
            Final = final;
            Cruce = cruce;
            EsCurva = Vector3.Dot(entrada, salida) < 0.99f;
            Vector3 avance = final - inicio;
            float control = EsCurva ? Vector3.Dot(avance, entrada) * 0.55228475f : avance.magnitude / 3f;
            controlEntrada = inicio + entrada * control;
            controlSalida = final - salida * control;

            Vector3 anterior = inicio;
            for (int i = 1; i <= Divisiones; i++)
            {
                Vector3 punto = Posicion(i / (float)Divisiones);
                distancias[i] = distancias[i - 1] + Vector3.Distance(anterior, punto);
                anterior = punto;
            }
        }

        internal Pose Evaluar(float distancia)
        {
            distancia = Mathf.Clamp(distancia, 0f, Longitud);
            int muestra = 1;
            while (muestra < Divisiones && distancias[muestra] < distancia)
                muestra++;

            float t = (muestra - 1 + Mathf.InverseLerp(distancias[muestra - 1],
                distancias[muestra], distancia)) / Divisiones;
            Vector3 entrada = Vector3.Lerp(controlEntrada - Inicio, controlSalida - controlEntrada, t);
            Vector3 salida = Vector3.Lerp(controlSalida - controlEntrada, Final - controlSalida, t);
            Vector3 frente = Vector3.Lerp(entrada, salida, t);
            float rumbo = Mathf.Atan2(frente.x, frente.z) * Mathf.Rad2Deg;
            return new Pose(Posicion(t), Quaternion.AngleAxis(rumbo, Vector3.up));
        }

        private Vector3 Posicion(float t)
        {
            Vector3 a = Vector3.Lerp(Inicio, controlEntrada, t);
            Vector3 b = Vector3.Lerp(controlEntrada, controlSalida, t);
            Vector3 c = Vector3.Lerp(controlSalida, Final, t);
            return Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
        }
    }

    private sealed class Carril
    {
        internal readonly Vector3 Origen;
        internal readonly Vector3 Final;
        internal readonly Vector3 Rumbo;
        internal readonly Tramo Recta;

        internal Carril(Vector3 origen, Vector3 final)
        {
            Origen = origen;
            Final = final;
            Rumbo = Vector3.ProjectOnPlane(final - origen, Vector3.up).normalized;
            Vector3 lateral = Vector3.Cross(Vector3.up, Rumbo) * SeparacionCarril;
            Recta = new Tramo(origen + lateral + Rumbo * EntradaCruce,
                final + lateral - Rumbo * EntradaCruce, Rumbo, Rumbo);
        }
    }

    internal readonly List<Tramo> Rectas = new List<Tramo>();

    internal CarrilesTrafico(IEnumerable<(Vector3 desde, Vector3 hasta)> calles, Func<Pose, bool> libre)
    {
        var carriles = new List<Carril>();
        var salidasPorCruce = new Dictionary<Vector3, List<Carril>>();
        foreach (var calle in calles)
        {
            Agregar(calle.desde, calle.hasta);
            Agregar(calle.hasta, calle.desde);
        }

        foreach (var carril in carriles)
        {
            if (!salidasPorCruce.TryGetValue(carril.Final, out var salidas))
                continue;

            bool hayCruce = salidas.Exists(siguiente => Mathf.Abs(Vector3.Dot(carril.Rumbo, siguiente.Rumbo)) < 0.5f);
            foreach (var salida in salidas)
            {
                if (salida.Final == carril.Origen)
                    continue;

                var paso = new Tramo(carril.Recta.Final, salida.Recta.Inicio, carril.Rumbo, salida.Rumbo,
                    hayCruce ? carril.Final : (Vector3?)null);
                if (LibreEnTodoElTramo(paso))
                {
                    paso.Siguientes.Add(salida.Recta);
                    carril.Recta.Siguientes.Add(paso);
                }
            }
        }

        // Un carril sin salida se descarta, junto con los giros que terminarían en él.
        bool cambio;
        do
        {
            cambio = false;
            foreach (var carril in carriles)
                cambio |= carril.Recta.Siguientes.RemoveAll(paso => paso.Siguientes[0].Siguientes.Count == 0) > 0;
        } while (cambio);
        foreach (var carril in carriles)
        {
            if (carril.Recta.Siguientes.Count > 0)
                Rectas.Add(carril.Recta);
        }

        void Agregar(Vector3 desde, Vector3 hasta)
        {
            if (Vector3.Distance(desde, hasta) <= EntradaCruce * 2f)
                return;
            var carril = new Carril(desde, hasta);
            if (!LibreEnTodoElTramo(carril.Recta))
                return;
            carriles.Add(carril);
            if (!salidasPorCruce.TryGetValue(desde, out var salidas))
            {
                salidas = new List<Carril>(4);
                salidasPorCruce.Add(desde, salidas);
            }
            salidas.Add(carril);
        }

        bool LibreEnTodoElTramo(Tramo tramo)
        {
            int pasos = Mathf.Max(1, Mathf.CeilToInt(tramo.Longitud / 1.25f));
            for (int i = 0; i <= pasos; i++)
            {
                if (!libre(tramo.Evaluar(tramo.Longitud * i / pasos)))
                    return false;
            }
            return true;
        }
    }
}
