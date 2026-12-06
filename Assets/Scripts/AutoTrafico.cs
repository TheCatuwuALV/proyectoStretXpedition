using UnityEngine;

internal sealed class AutoTrafico
{
    internal static readonly Vector3 CentroCaja = Vector3.up * 0.69f;
    internal static readonly Vector3 MediaCaja = new Vector3(0.93f, 0.54f, 1.94f);
    private const float RadioRueda = 0.292f;
    private const float AnguloFarosAbiertos = -48f;

    private readonly Transform[] ruedas = new Transform[4];
    private readonly Transform[] faros = new Transform[2];
    private float vueltas;
    private float anguloDireccion;
    private float anguloFaros;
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

    internal AutoTrafico(Transform padre, ModeloMiataTrafico.Pieza[] piezas)
    {
        var objeto = new GameObject("Miata de tráfico");
        objeto.SetActive(false);
        objeto.transform.SetParent(padre, false);

        // El orden del recurso es carrocería, cristal, ruedas y faros.
        piezas[0].Montar(objeto.transform);
        piezas[1].Montar(objeto.transform);
        for (int i = 0; i < ruedas.Length; i++)
            ruedas[i] = piezas[2 + i].Montar(objeto.transform);
        for (int i = 0; i < faros.Length; i++)
            faros[i] = piezas[2 + ruedas.Length + i].Montar(objeto.transform);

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
        anguloFaros = 0f;
        ActualizarPiezas();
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
        anguloFaros = Mathf.MoveTowards(anguloFaros, AnguloFarosAbiertos, 105f * tiempo);
        ActualizarPiezas();
    }

    private void ActualizarPiezas()
    {
        Quaternion rodar = Quaternion.AngleAxis(vueltas, Vector3.right);
        Quaternion direccion = Quaternion.AngleAxis(anguloDireccion, Vector3.up);
        for (int i = 0; i < ruedas.Length; i++)
            ruedas[i].localRotation = i < 2 ? direccion * rodar : rodar;
        Quaternion abrir = Quaternion.AngleAxis(anguloFaros, Vector3.right);
        foreach (var faro in faros)
            faro.localRotation = abrir;
    }
}
