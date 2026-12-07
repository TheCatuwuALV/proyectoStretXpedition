using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class BailarinDelDuelo
{
    internal enum Paso { Entrada, Robot, PoseT, Cadera, Griddy, Patas, Vuelta, Reverencia }

    private const float Piso = 0.045f;
    private readonly Transform raiz;
    private readonly bool policia;
    private readonly Articulacion cadera;
    private readonly Articulacion pecho;
    private readonly Articulacion cabeza;
    private readonly Articulacion cola;
    private readonly Articulacion puntaCola;
    private readonly Articulacion[] brazos;
    private readonly Articulacion[] codos;
    private readonly Articulacion[] piernas;
    private readonly Articulacion[] rodillas;
    private readonly Articulacion[] pies;
    private readonly Articulacion[] patasDelanteras;

    internal BailarinDelDuelo(Transform raiz, Transform modelo, bool policia)
    {
        this.raiz = raiz;
        this.policia = policia;
        var huesos = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (var pieza in modelo.GetComponentsInChildren<Transform>(true))
            huesos.TryAdd(pieza.name, pieza);

        cadera = new Articulacion(huesos, modelo, "Hips");
        pecho = new Articulacion(huesos, modelo, "Chest");
        cabeza = new Articulacion(huesos, modelo, "Head");
        cola = new Articulacion(huesos, modelo, "Tail01");
        puntaCola = new Articulacion(huesos, modelo, "Tail02");
        brazos = Par(huesos, modelo, policia ? "UpperArm" : "ForeUpper");
        codos = Par(huesos, modelo, policia ? "LowerArm" : "ForeLower");
        piernas = Par(huesos, modelo, policia ? "UpperLeg" : "HindUpper");
        rodillas = Par(huesos, modelo, policia ? "LowerLeg" : "HindLower");
        pies = Par(huesos, modelo, policia ? "Foot" : "HindPaw");
        foreach (var pie in pies)
            pie.MarcarSuela(modelo.position.y);

        if (policia)
        {
            var manos = Par(huesos, modelo, "Hand");
            for (int i = 0; i < brazos.Length; i++)
            {
                Vector3 direccion = modelo.right * (2 * i - 1);
                brazos[i].CapturarExtension(codos[i], direccion);
                codos[i].CapturarExtension(manos[i], direccion);
            }
            Reposo();
        }
        else
        {
            patasDelanteras = Par(huesos, modelo, "ForePaw");
            foreach (var pata in patasDelanteras)
                pata.MarcarSuela(modelo.position.y);
        }
    }

    private static Articulacion[] Par(Dictionary<string, Transform> huesos, Transform modelo, string parte)
    {
        return new[] { new Articulacion(huesos, modelo, "Left" + parte),
            new Articulacion(huesos, modelo, "Right" + parte) };
    }

    internal void Bailar(Paso paso, float avance)
    {
        Reposo();
        float fase = avance * 8f * Mathf.PI;
        float onda = Mathf.Sin(fase);
        float mezcla = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(7f * Mathf.Min(avance, 1f - avance)));
        float x = 0f, y = 0f, z = 0f, giro = 0f;

        switch (paso)
        {
            case Paso.Entrada:
                cabeza.Girar(-6f * mezcla, Mathf.Lerp(-28f, 5f, avance) * mezcla, 10f * mezcla);
                if (!policia)
                    cola.Girar(0f, 24f * onda * mezcla, 0f);
                break;
            case Paso.PoseT:
                foreach (var brazo in brazos)
                    brazo.Extendido(mezcla);
                foreach (var codo in codos)
                    codo.Extendido(mezcla);
                break;
            case Paso.Cadera:
                float sacudida = 0.5f + 0.5f * Mathf.Sin(2f * fase);
                giro = 31f * mezcla;
                y = (-0.14f + 0.042f * sacudida) * mezcla;
                cadera.Girar((-10f + 13f * sacudida) * mezcla, 3.5f * onda * mezcla, 4f * onda * mezcla);
                pecho.Girar(15f * mezcla, 0f, -5f * onda * mezcla);
                cabeza.Girar(-12f * mezcla, -12f * mezcla, 0f);
                for (int i = 0; i < piernas.Length; i++)
                {
                    piernas[i].Girar(-24f * mezcla, 0f, (2 * i - 1) * 8f * mezcla);
                    rodillas[i].Girar(47f * mezcla, 0f, 0f);
                    pies[i].Girar(-23f * mezcla, 0f, 0f);
                    brazos[i].Girar(-12f * mezcla, 0f, 0f);
                    codos[i].Girar(-24f * mezcla, 0f, 0f);
                }
                break;
            case Paso.Griddy:
                float pasoTalones = Mathf.Sin(fase * 0.5f);
                x = 0.19f * pasoTalones * mezcla;
                z = 0.27f * Mathf.Sin(avance * Mathf.PI) * mezcla;
                y = (0.015f + 0.09f * Mathf.Abs(onda)) * mezcla;
                giro = 12f * pasoTalones * mezcla;
                pecho.Girar(9f * mezcla, -10f * pasoTalones * mezcla, 5f * pasoTalones * mezcla);
                cabeza.Girar((-4f + 7f * onda) * mezcla, 0f, 0f);
                float manosArriba = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(7f * (avance - 0.43f)));
                for (int i = 0; i < piernas.Length; i++)
                {
                    int lado = 2 * i - 1;
                    float pasoPie = lado * pasoTalones;
                    float levanta = Mathf.Max(0f, pasoPie);
                    piernas[i].Girar((-12f - 23f * pasoPie) * mezcla, 0f, 0f);
                    rodillas[i].Girar((12f + 34f * levanta) * mezcla, 0f, 0f);
                    pies[i].Girar((-7f - 18f * levanta) * mezcla, 0f, 0f);
                    brazos[i].Girar((-10f + 35f * pasoPie - 42f * manosArriba) * mezcla,
                        0f, lado * 16f * manosArriba * mezcla);
                    codos[i].Girar((-23f - 61f * manosArriba) * mezcla, 0f, 0f);
                }
                break;
            case Paso.Robot:
                float marca = Mathf.Round(2f * onda) * 0.5f;
                x = 0.15f * marca * mezcla;
                y = 0.055f * Mathf.Abs(marca) * mezcla;
                giro = -17f * marca * mezcla;
                pecho.Girar(0f, 16f * marca * mezcla, -10f * marca * mezcla);
                cabeza.Girar(0f, -18f * marca * mezcla, 0f);
                for (int i = 0; i < brazos.Length; i++)
                {
                    int lado = 2 * i - 1;
                    brazos[i].Girar((-20f + 18f * lado * marca) * mezcla, 0f, lado * 20f * mezcla);
                    codos[i].Girar((-64f - 16f * lado * marca) * mezcla, 0f, 0f);
                }
                break;
            case Paso.Patas:
                y = 0.20f * Mathf.Max(0f, onda) * mezcla;
                x = 0.21f * Mathf.Sin(fase * 0.5f) * mezcla;
                pecho.Girar(-8f * Mathf.Abs(onda) * mezcla, 0f, 0f);
                cabeza.Girar(9f * onda * mezcla, 12f * onda * mezcla, 0f);
                for (int i = 0; i < brazos.Length; i++)
                {
                    float patada = (2 * i - 1) * Mathf.Sin(fase * 0.5f) * mezcla;
                    brazos[i].Girar(29f * patada, 0f, 0f);
                    codos[i].Girar(-17f * Mathf.Abs(patada), 0f, 0f);
                    piernas[i].Girar(-13f * patada, 0f, 0f);
                }
                MoverCola(onda, mezcla);
                break;
            case Paso.Vuelta:
                giro = 360f * Mathf.SmoothStep(0f, 1f, avance);
                y = 0.44f * Mathf.Sin(avance * Mathf.PI);
                pecho.Girar(-16f * mezcla, 0f, -9f * mezcla);
                cabeza.Girar(6f * mezcla, 18f * mezcla, 8f * mezcla);
                for (int i = 0; i < brazos.Length; i++)
                {
                    brazos[i].Girar(16f * mezcla, 0f, 0f);
                    codos[i].Girar(-37f * mezcla, 0f, 0f);
                    rodillas[i].Girar(21f * mezcla, 0f, 0f);
                }
                MoverCola(onda, mezcla);
                break;
            case Paso.Reverencia:
                y = -0.055f * mezcla;
                pecho.Girar(14f * mezcla, 0f, 0f);
                cabeza.Girar(-18f * mezcla, 11f * onda * mezcla, 13f * mezcla);
                for (int i = 0; i < brazos.Length; i++)
                {
                    brazos[i].Girar(32f * mezcla, 0f, (2 * i - 1) * 6f * mezcla);
                    codos[i].Girar(-65f * mezcla, 0f, 0f);
                }
                MoverCola(Mathf.Sin(fase * 2f), mezcla);
                break;
        }

        raiz.SetLocalPositionAndRotation(new Vector3(x, Piso + y, z), Quaternion.Euler(0f, giro, 0f));
        float apoyo = Mathf.Min(pies[0].AlturaSuela, pies[1].AlturaSuela);
        if (patasDelanteras != null)
            apoyo = Mathf.Min(apoyo, Mathf.Min(patasDelanteras[0].AlturaSuela, patasDelanteras[1].AlturaSuela));
        float piso = raiz.parent.TransformPoint(Vector3.up * Piso).y;
        if (apoyo < piso)
            raiz.localPosition += Vector3.up * (piso - apoyo);
    }

    private void MoverCola(float onda, float mezcla)
    {
        cola.Girar(-7f * mezcla, 36f * onda * mezcla, 0f);
        puntaCola.Girar(0f, 21f * onda * mezcla, 7f * mezcla);
    }

    private void Reposo()
    {
        cadera.Reposo();
        pecho.Reposo();
        cabeza.Reposo();
        cola.Reposo();
        puntaCola.Reposo();
        for (int i = 0; i < brazos.Length; i++)
        {
            brazos[i].Reposo();
            codos[i].Reposo();
            piernas[i].Reposo();
            rodillas[i].Reposo();
            pies[i].Reposo();
        }
    }

    private sealed class Articulacion
    {
        private readonly Transform hueso;
        private readonly Quaternion reposo;
        private readonly Quaternion ejesEnPadre;
        private readonly Quaternion ejesInversos;
        private Quaternion extendida;
        private Vector3 suela;

        internal Articulacion(Dictionary<string, Transform> huesos, Transform modelo, string nombre)
        {
            huesos.TryGetValue(nombre, out hueso);
            if (hueso == null)
                return;
            reposo = extendida = hueso.localRotation;
            ejesEnPadre = Quaternion.Inverse(hueso.parent.rotation) * modelo.rotation;
            ejesInversos = Quaternion.Inverse(ejesEnPadre);
        }

        internal float AlturaSuela => hueso != null ? hueso.TransformPoint(suela).y : float.PositiveInfinity;

        internal void MarcarSuela(float piso)
        {
            if (hueso != null)
            {
                Vector3 punto = hueso.position;
                punto.y = piso;
                suela = hueso.InverseTransformPoint(punto);
            }
        }

        internal void CapturarExtension(Articulacion articulacionSiguiente, Vector3 direccion)
        {
            if (hueso == null || articulacionSiguiente.hueso == null)
                return;
            Vector3 actual = articulacionSiguiente.hueso.position - hueso.position;
            if (actual.sqrMagnitude < 0.000001f)
                return;
            hueso.rotation = Quaternion.FromToRotation(actual, direccion) * hueso.rotation;
            extendida = hueso.localRotation;
        }

        internal void Extendido(float mezcla)
        {
            if (hueso != null)
                hueso.localRotation = Quaternion.Slerp(reposo, extendida, mezcla);
        }

        internal void Girar(float x, float y, float z)
        {
            if (hueso != null)
                hueso.localRotation = ejesEnPadre * Quaternion.Euler(x, y, z) * ejesInversos * reposo;
        }

        internal void Reposo()
        {
            if (hueso != null)
                hueso.localRotation = reposo;
        }
    }
}
