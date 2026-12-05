using System.Collections.Generic;
using UnityEngine;

internal sealed class RivalDelDistrito
{
    private const float AlturaEscalon = 0.2f;
    private const float SeparacionAlVolver = 9f;
    private static readonly int Paso = Animator.StringToHash("PasoRival");
    private readonly DistritoMisiones distrito;
    private readonly RedCalles calles;
    private readonly Transform cuerpo;
    private readonly Transform modelo;
    private readonly Vector3 inicio;
    private readonly Quaternion orientacionModelo;
    private readonly Animator animador;
    private readonly bool tienePaso;
    private readonly List<Vector3> ruta = new List<Vector3>();
    private int puntoRuta;
    private Vector3 metaPatrulla;
    private Vector3 ultimoJugador;
    private float siguienteRuta;
    private float persigueHasta;
    private float tiempoBloqueado;
    private float rapidezDePartida = 1f;
    private float velocidadVertical;

    public bool Policia { get; }
    public ZonaRitmo Zona => Policia ? ZonaRitmo.Policia : ZonaRitmo.Perro;
    public CancionRitmo Pista { get; private set; }
    public bool SigueAlJugador { get; private set; }
    private float RadioEncuentro => Policia ? 0.78f : 0.92f;

    public void ConfigurarPartida(bool activo, float rapidez, CancionRitmo pista)
    {
        rapidezDePartida = rapidez;
        Pista = pista;
        cuerpo.gameObject.SetActive(activo);
        if (activo)
            Reubicar();
    }

    public RivalDelDistrito(DistritoMisiones distrito, RedCalles calles, Transform modelo,
        bool policia, Vector3 inicio)
    {
        this.distrito = distrito;
        this.calles = calles;
        this.modelo = modelo;
        this.inicio = inicio;
        Policia = policia;
        orientacionModelo = modelo.rotation;
        cuerpo = new GameObject(policia ? "Cuerpo del policía" : "Cuerpo del perro").transform;
        cuerpo.SetParent(modelo.parent, false);
        cuerpo.SetPositionAndRotation(modelo.position, orientacionModelo);
        modelo.SetParent(cuerpo, true);

        animador = modelo.GetComponentInChildren<Animator>(true);
        if (animador != null && animador.applyRootMotion)
            animador.applyRootMotion = false;

        tienePaso = animador != null && animador.runtimeAnimatorController != null
            && System.Array.Exists(animador.parameters, p => p.nameHash == Paso
                && p.type == AnimatorControllerParameterType.Float);
        cuerpo.gameObject.SetActive(false);
        modelo.gameObject.SetActive(true);
    }

    public void Reubicar(Vector3? evitar = null)
    {
        SigueAlJugador = false;
        velocidadVertical = 0f;
        tiempoBloqueado = 0f;
        persigueHasta = 0f;
        ruta.Clear();
        siguienteRuta = 0f;
        Vector3 regreso = inicio;
        if (evitar.HasValue && Vector3.ProjectOnPlane(evitar.Value - inicio, Vector3.up).sqrMagnitude
            < SeparacionAlVolver * SeparacionAlVolver)
            regreso = calles.ElegirPatrulla(inicio, evitar.Value);

        metaPatrulla = regreso;
        cuerpo.SetPositionAndRotation(distrito.Suelo(regreso), orientacionModelo);
        AlinearModelo();
        AnimarPaso(0f, 0f);
    }

    public void AlinearModelo()
    {
        // Las animaciones del FBX pueden incluir curvas en su Transform raíz.
        if (modelo != null && cuerpo.gameObject.activeInHierarchy)
            modelo.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    public bool Patrullar(Vector3 jugadorAnterior, Vector3 jugador, float tiempo, bool puedeEncontrarse)
    {
        bool seguia = SigueAlJugador;
        SigueAlJugador = false;
        if (modelo == null || !modelo.gameObject.activeInHierarchy)
            return false;

        Vector3 actual = cuerpo.position;
        if (!distrito.BuscarApoyo(actual, out Vector3 suelo))
        {
            Reubicar(jugador);
            return false;
        }
        actual.y = Mathf.Max(actual.y, suelo.y);

        if (actual.y - suelo.y > AlturaEscalon)
        {
            MoverConGravedad(actual, suelo.y, tiempo);
            AnimarPaso(0f, tiempo);
            return false;
        }

        Vector3 separacion = jugador - actual;
        bool aLaMismaAltura = Mathf.Abs(separacion.y) < 2.05f;
        Vector3 jugadorEnElSuelo = distrito.Suelo(jugador);
        float radioVision = Policia ? 18f : 14f;
        if (!puedeEncontrarse)
            persigueHasta = 0f;
        else if (aLaMismaAltura && separacion.sqrMagnitude < radioVision * radioVision
            && (separacion.sqrMagnitude < 6f * 6f || calles.PasoLibre(suelo, jugadorEnElSuelo)))
        {
            ultimoJugador = jugadorEnElSuelo;
            persigueHasta = Time.time + (Policia ? 11f : 8f);
        }
        SigueAlJugador = puedeEncontrarse && Time.time < persigueHasta;

        if (puedeEncontrarse && aLaMismaAltura
            && DistritoMisiones.DistanciaAlRecorrido(actual, jugadorAnterior, jugador) <= RadioEncuentro
            && calles.PasoLibre(suelo, jugadorEnElSuelo))
        {
            MoverConGravedad(actual, suelo.y, tiempo);
            AnimarPaso(0f, 0f);
            return true;
        }

        if (seguia != SigueAlJugador)
            siguienteRuta = 0f;
        if (!SigueAlJugador && ((metaPatrulla - suelo).sqrMagnitude < 0.25f || tiempoBloqueado >= 1.5f))
        {
            metaPatrulla = calles.ElegirPatrulla(suelo, metaPatrulla);
            siguienteRuta = 0f;
            tiempoBloqueado = 0f;
        }
        Vector3 objetivo = SiguientePaso(suelo, SigueAlJugador ? ultimoJugador : metaPatrulla);
        objetivo.y = actual.y;
        Vector3 hacia = objetivo - actual;

        if (hacia.sqrMagnitude < 0.075f)
        {
            MoverConGravedad(actual, suelo.y, tiempo);
            AnimarPaso(0f, tiempo);
            tiempoBloqueado += tiempo;
            return false;
        }

        float velocidad = SigueAlJugador ? (Policia ? 3.1f : 3.35f) : (Policia ? 1.25f : 1.65f);
        velocidad *= rapidezDePartida;
        Vector3 siguiente = Vector3.MoveTowards(actual, objetivo, velocidad * tiempo);
        bool contacto = aLaMismaAltura && DetenerAlContacto(actual, separacion, ref siguiente);
        bool pasoLibre = distrito.BuscarApoyo(siguiente, out Vector3 apoyo)
            && apoyo.y - suelo.y <= AlturaEscalon
            && calles.PasoLibre(suelo, apoyo);

        MoverConGravedad(pasoLibre ? siguiente : actual, pasoLibre ? apoyo.y : suelo.y, tiempo);

        Quaternion giro = Quaternion.LookRotation(hacia) * orientacionModelo;
        cuerpo.rotation = Quaternion.RotateTowards(cuerpo.rotation, giro, 540f * tiempo);
        float recorrido = Vector3.ProjectOnPlane(cuerpo.position - actual, Vector3.up).magnitude;
        tiempoBloqueado = recorrido > 0.001f ? 0f : tiempoBloqueado + tiempo;
        AnimarPaso(tiempo > 0f ? recorrido / tiempo : 0f, tiempo);
        return pasoLibre && contacto && puedeEncontrarse;
    }

    private Vector3 SiguientePaso(Vector3 desde, Vector3 destino)
    {
        if (calles.PasoLibre(desde, destino))
        {
            siguienteRuta = 0f;
            return destino;
        }
        if (Time.time >= siguienteRuta)
        {
            calles.BuscarRuta(desde, destino, ruta);
            puntoRuta = 0;
            siguienteRuta = Time.time + 0.45f;
        }

        while (puntoRuta < ruta.Count && (ruta[puntoRuta] - desde).sqrMagnitude < 0.09f)
            puntoRuta++;
        return puntoRuta < ruta.Count ? ruta[puntoRuta] : desde;
    }

    private void MoverConGravedad(Vector3 posicion, float alturaDelSuelo, float tiempo)
    {
        float siguienteVelocidad = velocidadVertical + Physics.gravity.y * tiempo;
        posicion.y += (velocidadVertical + siguienteVelocidad) * 0.5f * tiempo;
        velocidadVertical = posicion.y > alturaDelSuelo ? siguienteVelocidad : 0f;
        posicion.y = Mathf.Max(posicion.y, alturaDelSuelo);
        cuerpo.position = posicion;
    }

    private bool DetenerAlContacto(Vector3 origen, Vector3 separacion, ref Vector3 siguiente)
    {
        Vector3 paso = siguiente - origen;
        float longitud = paso.magnitude;
        if (longitud <= 0.0001f)
            return false;

        Vector3 direccion = paso / longitud;
        separacion.y = 0f;
        float proyeccion = Vector3.Dot(separacion, direccion);
        if (proyeccion <= 0f)
            return false;

        float distanciaLateral2 = (separacion - direccion * proyeccion).sqrMagnitude;
        float radio2 = RadioEncuentro * RadioEncuentro;
        if (distanciaLateral2 > radio2)
            return false;

        // Recorta el paso en la primera intersección con el radio del encuentro.
        float entrada = proyeccion - Mathf.Sqrt(radio2 - distanciaLateral2);
        if (entrada > longitud)
            return false;

        siguiente = origen + direccion * Mathf.Max(0f, entrada);
        return true;
    }

    private void AnimarPaso(float velocidad, float tiempo)
    {
        if (!tienePaso || animador == null)
            return;

        float pasoBase = velocidad / rapidezDePartida;
        float paso = Mathf.Clamp01(pasoBase / (Policia ? 1.25f : 1.65f));
        if (Policia)
            animador.speed = Mathf.Clamp(velocidad / 1.25f, 0.68f, 2.2f);
        else
        {
            paso += Mathf.InverseLerp(1.65f, 3.35f, pasoBase);
            animador.speed = rapidezDePartida;
        }

        if (tiempo > 0f)
            animador.SetFloat(Paso, paso, 0.12f, tiempo);
        else
            animador.SetFloat(Paso, paso);
    }
}
