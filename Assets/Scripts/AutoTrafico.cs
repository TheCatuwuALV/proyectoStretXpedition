using System.Collections.Generic;
using UnityEngine;

internal sealed class AutoTrafico
{
    internal static readonly Vector3 CentroCaja = Vector3.up * 0.69f;
    internal static readonly Vector3 MediaCaja = new Vector3(0.93f, 0.54f, 1.94f);
    private const float RadioRueda = 0.292f;

    private readonly List<Rueda> ruedas = new List<Rueda>(4);
    private readonly Transform modelo;
    private readonly Quaternion rotacionDelModelo;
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

        var montaje = new GameObject("Montaje de la carrocería").transform;
        montaje.SetParent(objeto.transform, false);
        modelo = Object.Instantiate(original, montaje, false);
        rotacionDelModelo = modelo.localRotation;
        foreach (var collider in modelo.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (var animador in modelo.GetComponentsInChildren<Animator>(true))
        {
            if (animador.applyRootMotion)
                animador.applyRootMotion = false;
        }

        modelo.SetLocalPositionAndRotation(Vector3.zero, rotacionDelModelo);
        var piezas = modelo.GetComponentsInChildren<Transform>(true);
        AlinearMontaje(montaje, piezas);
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

    private static void AlinearMontaje(Transform montaje, Transform[] piezas)
    {
        Transform delanteraIzq = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Del_Izq");
        Transform delanteraDer = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Del_Der");
        Transform traseraIzq = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Tras_Izq");
        Transform traseraDer = ScooterConduccion.BuscarPieza(piezas, "Auto_Rueda_Tras_Der");
        Transform cristal = ScooterConduccion.BuscarPieza(piezas, "RoadsterVidrio_Malla");
        if (delanteraIzq == null || delanteraDer == null || traseraIzq == null || traseraDer == null
            || cristal == null || !cristal.TryGetComponent(out MeshFilter filtro) || filtro.sharedMesh == null)
            return;

        Vector3 frenteIzq = montaje.InverseTransformPoint(delanteraIzq.position);
        Vector3 frenteDer = montaje.InverseTransformPoint(delanteraDer.position);
        Vector3 atrasIzq = montaje.InverseTransformPoint(traseraIzq.position);
        Vector3 atrasDer = montaje.InverseTransformPoint(traseraDer.position);
        Vector3 frente = (frenteIzq + frenteDer - atrasIzq - atrasDer) * 0.5f;
        Vector3 lateral = (frenteDer + atrasDer - frenteIzq - atrasIzq) * 0.5f;
        Vector3 arriba = Vector3.Cross(frente, lateral);
        if (arriba.sqrMagnitude < 0.0001f)
            return;

        Vector3 centroRuedas = (frenteIzq + frenteDer + atrasIzq + atrasDer) * 0.25f;
        Vector3 cabina = montaje.InverseTransformPoint(cristal.TransformPoint(filtro.sharedMesh.bounds.center));
        if (Vector3.Dot(arriba, cabina - centroRuedas) < 0f)
            arriba = -arriba;

        // El plano de las ruedas determina la inclinación. El cristal indica qué lado va arriba.
        Quaternion enderezar = Quaternion.Inverse(Quaternion.LookRotation(frente, arriba));
        montaje.SetLocalPositionAndRotation(
            Vector3.up * (RadioRueda - (enderezar * centroRuedas).y), enderezar);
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
        modelo.SetLocalPositionAndRotation(Vector3.zero, rotacionDelModelo);
    }

    internal void TomarTramo(CarrilesTrafico.Tramo tramo)
    {
        Tramo = tramo;
        Avance = 0f;
        Siguiente = tramo.Siguientes[Random.Range(0, tramo.Siguientes.Count)];
    }

    internal void Animar(float tiempo)
    {
        // La animación de los faros usa el FBX. La orientación del chasis la conserva el montaje.
        modelo.SetLocalPositionAndRotation(Vector3.zero, rotacionDelModelo);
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
