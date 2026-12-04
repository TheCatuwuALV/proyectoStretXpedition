using UnityEngine;

internal sealed class RivalDelDistrito
{
    private const float AlturaEscalon = 0.2f;
    private const float SeparacionAlVolver = 1.8f;
    private static readonly int Paso = Animator.StringToHash("PasoRival");
    private readonly DistritoMisiones distrito;
    private readonly Transform cuerpo;
    private readonly Transform modelo;
    private readonly Vector3 zona;
    private readonly Vector3 patrulla;
    private readonly Quaternion orientacionModelo;
    private readonly Animator animador;
    private readonly bool tienePaso;
    private bool ida;
    private float rapidezDePartida = 1f;
    private float velocidadVertical;

    public bool Policia { get; }
    public CancionRitmo Pista { get; private set; }
    public bool SigueAlJugador { get; private set; }
    private float RadioEncuentro => Policia ? 0.78f : 0.92f;

    public void ConfigurarPartida(float rapidez, CancionRitmo pista)
    {
        rapidezDePartida = rapidez;
        Pista = pista;
    }

    public RivalDelDistrito(DistritoMisiones distrito, Transform modelo, bool policia,
        Vector3 zona, Vector3 patrulla)
    {
        this.distrito = distrito;
        this.modelo = modelo;
        this.zona = zona;
        this.patrulla = patrulla;
        Policia = policia;
        orientacionModelo = modelo.rotation;
        cuerpo = new GameObject(policia ? "Cuerpo del policía" : "Cuerpo del perro").transform;
        cuerpo.SetParent(modelo.parent, false);
        cuerpo.SetPositionAndRotation(modelo.position, orientacionModelo);
        modelo.SetParent(cuerpo, true);

        animador = modelo.GetComponentInChildren<Animator>();
        if (animador != null && animador.applyRootMotion)
            animador.applyRootMotion = false;

        tienePaso = animador != null && animador.runtimeAnimatorController != null
            && System.Array.Exists(animador.parameters, p => p.nameHash == Paso
                && p.type == AnimatorControllerParameterType.Float);
        Reubicar();
    }

    public void Reubicar(Vector3? evitar = null)
    {
        SigueAlJugador = false;
        velocidadVertical = 0f;
        Vector3 inicio = zona - patrulla;
        ida = !evitar.HasValue || Vector3.ProjectOnPlane(evitar.Value - inicio, Vector3.up).sqrMagnitude
            >= SeparacionAlVolver * SeparacionAlVolver;
        cuerpo.SetPositionAndRotation(distrito.Suelo(ida ? inicio : zona + patrulla), orientacionModelo);
        AlinearModelo();
        AnimarPaso(0f, 0f);
    }

    public void AlinearModelo()
    {
        // Las animaciones del FBX pueden incluir curvas en su Transform raíz.
        if (modelo != null)
            modelo.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    public bool Patrullar(Vector3 jugadorAnterior, Vector3 jugador, float tiempo, bool puedeEncontrarse)
    {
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
        SigueAlJugador = puedeEncontrarse && separacion.sqrMagnitude < 4.4f * 4.4f
            && (zona - actual).sqrMagnitude < 7f * 7f;

        if (puedeEncontrarse && aLaMismaAltura
            && DistritoMisiones.DistanciaAlRecorrido(actual, jugadorAnterior, jugador) <= RadioEncuentro)
        {
            MoverConGravedad(actual, suelo.y, tiempo);
            AnimarPaso(0f, 0f);
            return true;
        }

        Vector3 objetivo = SigueAlJugador ? jugador : zona + (ida ? patrulla : -patrulla);
        objetivo.y = actual.y;
        Vector3 hacia = objetivo - actual;

        if (hacia.sqrMagnitude < 0.075f)
        {
            if (!SigueAlJugador)
                ida = !ida;
            MoverConGravedad(actual, suelo.y, tiempo);
            AnimarPaso(0f, tiempo);
            return false;
        }

        float velocidad = SigueAlJugador ? (Policia ? 3.1f : 3.35f) : (Policia ? 1.25f : 1.65f);
        velocidad *= rapidezDePartida;
        Vector3 siguiente = Vector3.MoveTowards(actual, objetivo, velocidad * tiempo);
        bool contacto = aLaMismaAltura && DetenerAlContacto(actual, separacion, ref siguiente);
        Vector3 altura = Vector3.up * 0.42f;
        bool pasoLibre = distrito.BuscarApoyo(siguiente, out Vector3 apoyo)
            && apoyo.y - suelo.y <= AlturaEscalon
            && !Physics.Linecast(suelo + altura, apoyo + altura, ~0, QueryTriggerInteraction.Ignore);

        MoverConGravedad(pasoLibre ? siguiente : actual, pasoLibre ? apoyo.y : suelo.y, tiempo);

        Quaternion giro = Quaternion.LookRotation(hacia) * orientacionModelo;
        cuerpo.rotation = Quaternion.RotateTowards(cuerpo.rotation, giro, 540f * tiempo);
        float recorrido = Vector3.ProjectOnPlane(cuerpo.position - actual, Vector3.up).magnitude;
        AnimarPaso(tiempo > 0f ? recorrido / tiempo : 0f, tiempo);
        return pasoLibre && contacto && puedeEncontrarse;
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
