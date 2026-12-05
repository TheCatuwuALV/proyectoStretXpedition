using System.Collections.Generic;
using UnityEngine;

internal sealed class AutoTrafico
{
    internal static readonly Vector3 CentroCaja = Vector3.up * 0.69f;
    internal static readonly Vector3 MediaCaja = new Vector3(0.93f, 0.54f, 1.94f);
    private const float RadioRueda = 0.292f;

    private readonly List<Rueda> ruedas = new List<Rueda>(4);
    private float vueltas;
    private float anguloDireccion;
    private Vector3 ultimaPosicionVisual;

    internal readonly Rigidbody Cuerpo;
    internal readonly BoxCollider Caja;
    internal CarrilesTrafico.Tramo Tramo;
    internal CarrilesTrafico.Tramo Siguiente;
    internal float Avance;
    internal float Velocidad;
    internal float VelocidadCrucero;
    internal float TiempoBloqueado;
    internal Vector3? Reserva;
    internal bool SaliendoDelCruce;
    internal bool TocaJugador;
    internal bool Activo => Cuerpo.gameObject.activeSelf;

    private sealed class Rueda
    {
        internal readonly Transform Pivote;
        internal readonly Quaternion Reposo;
        internal readonly Vector3 Eje;
        internal readonly Vector3 Arriba;
        internal readonly bool Delantera;

        internal Rueda(Transform pivote, Transform auto)
        {
            Pivote = pivote;
            Reposo = pivote.localRotation;
            Eje = pivote.InverseTransformDirection(auto.right);
            Arriba = pivote.InverseTransformDirection(auto.up);
            Delantera = pivote.name.StartsWith("Auto_Rueda_Del_", System.StringComparison.Ordinal);
        }
    }

    internal AutoTrafico(Transform padre, Transform original)
    {
        var objeto = new GameObject("Miata de tráfico");
        objeto.SetActive(false);
        objeto.transform.SetParent(padre, false);
        var modelo = Object.Instantiate(original, objeto.transform, false);
        modelo.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var collider in modelo.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var animador in modelo.GetComponentsInChildren<Animator>(true))
            animador.applyRootMotion = false;

        var piezas = modelo.GetComponentsInChildren<Transform>(true);
        Transform delantera = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Del_Izq");
        Transform trasera = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Tras_Izq");
        if (delantera != null && trasera != null)
        {
            Vector3 eje = objeto.transform.InverseTransformDirection(delantera.position - trasera.position);
            Vector3 frente = Vector3.ProjectOnPlane(eje, Vector3.up);
            if (frente.sqrMagnitude > 0.01f)
                modelo.localRotation = Quaternion.Inverse(Quaternion.LookRotation(frente));
        }
        foreach (var pieza in piezas)
        {
            if (pieza.name.StartsWith("Auto_Rueda_", System.StringComparison.Ordinal)
                && !pieza.name.EndsWith("_Malla", System.StringComparison.Ordinal))
                ruedas.Add(new Rueda(pieza, objeto.transform));
        }
        modelo.gameObject.SetActive(true);

        Cuerpo = objeto.AddComponent<Rigidbody>();
        Cuerpo.isKinematic = true;
        Cuerpo.useGravity = false;
        Cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
        Caja = objeto.AddComponent<BoxCollider>();
        Caja.center = CentroCaja;
        Caja.size = MediaCaja * 2f;
    }

    internal void Salir(CarrilesTrafico.Tramo tramo, float avance, Pose pose)
    {
        TomarTramo(tramo);
        Avance = avance;
        VelocidadCrucero = Random.Range(5f, 7f);
        Velocidad = VelocidadCrucero * 0.75f;
        TiempoBloqueado = 0f;
        Reserva = null;
        SaliendoDelCruce = false;
        TocaJugador = false;
        vueltas = 0f;
        anguloDireccion = 0f;
        ultimaPosicionVisual = pose.position;
        Cuerpo.transform.SetPositionAndRotation(pose.position, pose.rotation);
        Cuerpo.position = pose.position;
        Cuerpo.rotation = pose.rotation;
        Cuerpo.gameObject.SetActive(true);
    }

    internal void TomarTramo(CarrilesTrafico.Tramo tramo)
    {
        Tramo = tramo;
        Avance = 0f;
        Siguiente = tramo.Siguientes[Random.Range(0, tramo.Siguientes.Count)];
    }

    internal void Animar(float tiempo)
    {
        Vector3 posicion = Cuerpo.transform.position;
        vueltas = Mathf.Repeat(vueltas + Vector3.Distance(posicion, ultimaPosicionVisual)
            / RadioRueda * Mathf.Rad2Deg, 360f);
        ultimaPosicionVisual = posicion;

        Pose aqui = Tramo.Evaluar(Avance);
        Pose frente = Tramo.Evaluar(Avance + 0.65f);
        float giro = Vector3.SignedAngle(aqui.rotation * Vector3.forward, frente.rotation * Vector3.forward, Vector3.up);
        anguloDireccion = Mathf.MoveTowards(anguloDireccion, Mathf.Clamp(giro * 1.5f, -30f, 30f), 150f * tiempo);
        foreach (var rueda in ruedas)
        {
            Quaternion viraje = Quaternion.AngleAxis(rueda.Delantera ? anguloDireccion : 0f, rueda.Arriba);
            rueda.Pivote.localRotation = rueda.Reposo * viraje * Quaternion.AngleAxis(vueltas, rueda.Eje);
        }
    }
}
