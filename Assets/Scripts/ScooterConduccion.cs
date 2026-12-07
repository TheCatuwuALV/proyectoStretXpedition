using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class ScooterConduccion : MonoBehaviour
{
    [SerializeField] private RemMovimiento rem;
    [SerializeField, Min(0.1f)] private float velocidadMaxima = 8f;
    [SerializeField, Min(0.1f)] private float velocidadImpulso = 11.5f;
    [SerializeField, Min(0.1f)] private float velocidadReversa = 3f;
    [SerializeField, Min(0.1f)] private float aceleracion = 5f;
    [SerializeField, Min(0.1f)] private float frenado = 10f;
    [SerializeField, Min(0.1f)] private float giro = 105f;
    [SerializeField, Min(0.1f)] private float alcance = 1.6f;

    private enum Estado { APie, Subiendo, Conduciendo, Bajando }
    private const float DuracionSubida = 0.52f;
    private const float DuracionBajada = 0.42f;
    private const float VelocidadParaBajar = 0.15f;

    private CharacterController vehiculo;
    private CharacterController controladorRem;
    private CapsuleCollider capsulaRem;
    private Transform plataforma;
    private ScooterVisuales visuales;
    private PosturaRemEnScooter postura;
    private Estado estado;
    private bool restaurarCapsula;
    private bool salidaBloqueada;
    private bool pieIzquierdoPrimero;
    private float velocidad;
    private float caida;
    private float rapidezVisual;
    private float progreso;
    private float ladoSalida;
    private Vector3 posicionInicial;
    private Quaternion rotacionInicial;
    private Vector3 posicionFinal;
    private Vector3 posicionAntesDeSubir;
    private Quaternion rotacionAntesDeSubir;

    internal DistritoMisiones Distrito { get; set; }
    internal float Bateria { get; private set; } = 100f;
    internal bool EnMarcha => estado == Estado.Conduciendo;
    internal bool PuedeInteractuar => estado == Estado.APie || estado == Estado.Conduciendo;
    internal Vector3 PosicionRuedas => vehiculo != null ? vehiculo.transform.position : transform.position;
    internal Transform RaizFisica => vehiculo != null ? vehiculo.transform : transform;
    [SerializeField] private AudioClip sonidoImpulso;
    private AudioSource audioMotor;
    private AudioClip sonidoNormal;

    private void Awake()
    {
        audioMotor = GetComponent<AudioSource>();
        sonidoNormal = audioMotor != null ? audioMotor.clip : null;

        if (rem == null)
            rem = FindAnyObjectByType<RemMovimiento>();

        var piezas = GetComponentsInChildren<Transform>(true);
        plataforma = BuscarPieza(piezas, "Montura_Ren");
        Transform delantera = BuscarPieza(piezas, "Eje_Rueda_Delantera");
        Transform trasera = BuscarPieza(piezas, "Eje_Rueda_Trasera");
        if (rem == null || plataforma == null || delantera == null || trasera == null)
        {
            Debug.LogWarning("Scooter Conduccion necesita a Rem y el modelo original del scooter.", this);
            enabled = false;
            return;
        }

        controladorRem = rem.GetComponent<CharacterController>();
        capsulaRem = rem.GetComponent<CapsuleCollider>();
        Vector3 frente = Vector3.ProjectOnPlane(delantera.position - trasera.position, Vector3.up);
        var baseScooter = new GameObject("Scooter - Conduccion");
        baseScooter.transform.SetPositionAndRotation(transform.position, Quaternion.LookRotation(frente));
        baseScooter.transform.SetParent(transform.parent, true);

        var pivote = new GameObject("Inclinacion del scooter").transform;
        pivote.SetParent(baseScooter.transform, false);
        transform.SetParent(pivote, true);

        vehiculo = baseScooter.AddComponent<CharacterController>();
        vehiculo.radius = 0.36f;
        vehiculo.height = 1.45f;
        vehiculo.center = Vector3.up * 0.725f;
        vehiculo.stepOffset = 0.16f;
        vehiculo.skinWidth = 0.04f;
        vehiculo.minMoveDistance = 0f;

        float radioRueda = Mathf.Max(0.03f, 0.18f * transform.lossyScale.y);
        visuales = new ScooterVisuales(pivote, delantera, trasera,
            BuscarPieza(piezas, "Direccion"), radioRueda);
        postura = new PosturaRemEnScooter(rem.transform, piezas);
    }

    internal static Transform BuscarPieza(Transform[] piezas, string nombre)
    {
        return System.Array.Find(piezas, pieza => pieza.name == nombre);
    }

    private bool PuedeSubir()
    {
        if (!rem.enabled || !controladorRem.enabled || !controladorRem.isGrounded
            || !vehiculo.isGrounded
            || (plataforma.position - rem.transform.position).sqrMagnitude > alcance * alcance)
            return false;

        Vector3 destino = vehiculo.transform.position + Vector3.up * 0.85f;
        return !Physics.Linecast(rem.transform.position, destino, out RaycastHit contacto, ~0,
            QueryTriggerInteraction.Ignore) || contacto.collider == vehiculo
            || contacto.collider.transform.IsChildOf(vehiculo.transform);
    }

    private void Update()
    {
        if (rem == null || vehiculo == null || (Distrito != null && Distrito.ExploracionPausada))
        {
            ActualizarAudioMotor(false, false);
            return;
        }

        LeerControles(out bool interactuar, out float marcha, out bool frenar,
            out bool impulso, out float direccion);
        if (Distrito != null && Distrito.InteraccionUsada)
            interactuar = false;

        if (estado == Estado.APie && interactuar && PuedeSubir())
            IniciarSubida();
        else if (estado == Estado.Conduciendo && interactuar &&
            Mathf.Abs(velocidad) < VelocidadParaBajar && vehiculo.isGrounded)
            IniciarBajada();

        float tiempo = Time.deltaTime;
        bool conduciendo = estado == Estado.Conduciendo;
        float limiteImpulso = Mathf.Max(velocidadImpulso, velocidadMaxima);
        float objetivo = 0f;
        float cambio = aceleracion * 0.7f;
        bool conImpulso = false;
        if (conduciendo)
        {
            (objetivo, cambio, conImpulso) = ResolverMarcha(marcha, frenar, impulso, limiteImpulso);
        }
        velocidad = Mathf.MoveTowards(velocidad, objetivo, cambio * tiempo);

        float viraje = conduciendo ? direccion * Mathf.Clamp01(Mathf.Abs(velocidad) / 2f) : 0f;
        vehiculo.transform.Rotate(Vector3.up, viraje * Mathf.Sign(velocidad) * giro * tiempo, Space.World);
        Vector3 antes = vehiculo.transform.position;
        caida = vehiculo.isGrounded && caida < 0f ? -2f : caida + Physics.gravity.y * tiempo;
        Vector3 movimiento = vehiculo.transform.forward * velocidad + Vector3.up * caida;
        CollisionFlags contacto = vehiculo.Move(movimiento * tiempo);

        Vector3 avance = Vector3.ProjectOnPlane(vehiculo.transform.position - antes, Vector3.up);
        if (conduciendo)
            CambiarBateria(-avance.magnitude * (conImpulso ? 0.6f : 0.38f));

        float velocidadReal = tiempo > 0f ? avance.magnitude / tiempo : 0f;
        ActualizarAudioMotor(conduciendo && velocidadReal > 0.15f && Bateria > 0f, conImpulso);

        if (tiempo > 0f && (contacto & CollisionFlags.Sides) != 0)
            velocidad = Mathf.Sign(velocidad) * Mathf.Min(Mathf.Abs(velocidad), velocidadReal);

        rapidezVisual = Mathf.MoveTowards(rapidezVisual,
            Mathf.Clamp01(velocidadReal / limiteImpulso), 3f * tiempo);
        float intensidadPolvo = conduciendo && velocidad > 0f && vehiculo.isGrounded
            ? Mathf.InverseLerp(3.2f, limiteImpulso, velocidadReal) : 0f;
        visuales.Actualizar(Vector3.Dot(avance, vehiculo.transform.forward),
            viraje, rapidezVisual, intensidadPolvo, tiempo);

        if (Mathf.Abs(velocidad) > VelocidadParaBajar)
            salidaBloqueada = false;

        if (estado != Estado.APie)
            AnimarRem(tiempo);
    }

    private (float objetivo, float cambio, bool conImpulso) ResolverMarcha(
        float marcha, bool frenar, bool impulso, float limiteImpulso)
    {
        if (frenar || velocidad * marcha < 0f)
            return (0f, frenado, false);
        if (marcha == 0f || Bateria <= 0f)
            return (0f, aceleracion * 0.7f, false);
        if (marcha < 0f)
            return (-velocidadReversa, aceleracion, false);
        return impulso ? (limiteImpulso, aceleracion * 1.35f, true)
            : (velocidadMaxima, aceleracion, false);
    }

    private void ActualizarAudioMotor(bool enMovimiento, bool conImpulso)
    {
        if (audioMotor == null)
            return;

        AudioClip clip = conImpulso && sonidoImpulso != null
            ? sonidoImpulso
            : sonidoNormal;

        if (!enMovimiento || clip == null)
        {
            if (audioMotor.isPlaying)
                audioMotor.Stop();

            return;
        }

        if (audioMotor.clip != clip)
        {
            audioMotor.Stop();
            audioMotor.clip = clip;
        }

        if (!audioMotor.isPlaying)
            audioMotor.Play();
    }

    internal void CambiarBateria(float cantidad)
    {
        Bateria = Mathf.Clamp(Bateria + cantidad, 0f, 100f);
    }

    internal int PerderBateria(int puntos)
    {
        int anterior = Mathf.CeilToInt(Bateria);
        CambiarBateria(-puntos);
        return anterior - Mathf.CeilToInt(Bateria);
    }

    internal int PasarBache(int perdidaBateria)
    {
        velocidad *= 0.52f;
        return PerderBateria(perdidaBateria);
    }

    internal void DetenerParaEncuentro()
    {
        velocidad = 0f;
        rapidezVisual = 0f;
        visuales?.DetenerPolvo();
    }

    private void IniciarSubida()
    {
        posicionAntesDeSubir = rem.transform.position;
        rotacionAntesDeSubir = rem.transform.rotation;
        posicionInicial = posicionAntesDeSubir;
        rotacionInicial = rotacionAntesDeSubir;
        float ladoRem = Mathf.Sign(Vector3.Dot(
            posicionInicial - plataforma.position, vehiculo.transform.right));
        pieIzquierdoPrimero = postura.EsPieIzquierdo(-ladoRem);
        progreso = 0f;
        velocidad = 0f;

        restaurarCapsula = capsulaRem != null && capsulaRem.enabled;
        if (restaurarCapsula)
            capsulaRem.enabled = false;
        controladorRem.enabled = false;
        rem.enabled = false;
        postura.TomarControl();
        estado = Estado.Subiendo;
    }

    private void IniciarBajada()
    {
        ladoSalida = 1f;
        if (!BuscarSalida(ladoSalida, out posicionFinal))
        {
            ladoSalida = -1f;
            if (!BuscarSalida(ladoSalida, out posicionFinal))
            {
                salidaBloqueada = true;
                return;
            }
        }

        posicionInicial = rem.transform.position;
        rotacionInicial = rem.transform.rotation;
        postura.PrepararBajada();
        pieIzquierdoPrimero = postura.EsPieIzquierdo(ladoSalida);
        progreso = 0f;
        velocidad = 0f;
        salidaBloqueada = false;
        estado = Estado.Bajando;
    }

    private void AnimarRem(float tiempo)
    {
        Transform baseScooter = vehiculo.transform;
        float hastaLosPies = controladorRem.height * 0.5f - controladorRem.center.y;
        float flexion = postura.PuedePosar ? 0.09f + 0.10f * rapidezVisual : 0f;
        Vector3 posicionMontado = plataforma.position + Vector3.up * (hastaLosPies - flexion);

        float agarre = 1f;
        float primerPie = 1f;
        float segundoPie = 1f;
        if (estado == Estado.Conduciendo)
        {
            rem.transform.SetPositionAndRotation(posicionMontado, baseScooter.rotation);
        }
        else
        {
            bool subiendo = estado == Estado.Subiendo;
            float duracion = subiendo ? DuracionSubida : DuracionBajada;
            progreso = Mathf.MoveTowards(progreso, 1f, tiempo / duracion);
            float avance = Mathf.SmoothStep(0f, 1f, progreso);
            float arco = Mathf.Sin(Mathf.PI * progreso) * (subiendo ? 0.12f : 0.09f);
            Vector3 destino = subiendo ? posicionMontado : posicionFinal;
            rem.transform.SetPositionAndRotation(
                Vector3.Lerp(posicionInicial, destino, avance) + Vector3.up * arco,
                Quaternion.Slerp(rotacionInicial, baseScooter.rotation, avance));

            agarre = subiendo ? avance : 1f - avance;
            primerPie = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.73f, progreso));
            segundoPie = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.23f, 1f, progreso));
            if (!subiendo)
            {
                primerPie = 1f - primerPie;
                segundoPie = 1f - segundoPie;
            }

            if (progreso >= 1f)
            {
                if (subiendo)
                    estado = Estado.Conduciendo;
                else if (BuscarSalida(ladoSalida, out Vector3 disponible))
                {
                    RestaurarControl(disponible, baseScooter.rotation);
                    return;
                }
                else
                {
                    // Si algo ocupó el lado durante la bajada, vuelve a la plataforma.
                    posicionInicial = rem.transform.position;
                    rotacionInicial = rem.transform.rotation;
                    progreso = 0f;
                    salidaBloqueada = true;
                    estado = Estado.Subiendo;
                    return;
                }
            }
        }

        float pieIzquierdo = pieIzquierdoPrimero ? primerPie : segundoPie;
        float pieDerecho = pieIzquierdoPrimero ? segundoPie : primerPie;
        postura.Aplicar(visuales.Pivote, agarre, pieIzquierdo, pieDerecho,
            6f + 14f * rapidezVisual, -9f * visuales.Viraje);
    }

    private bool BuscarSalida(float lado, out Vector3 posicion)
    {
        float radio = controladorRem.radius;
        float mitad = controladorRem.height * 0.5f;
        Vector3 lateral = vehiculo.transform.right * lado;
        Vector3 punto = vehiculo.transform.position + lateral * (radio + 0.75f);
        posicion = default;

        Vector3 alturaRevision = Vector3.up * 0.65f;
        Vector3 inicioLateral = vehiculo.transform.position + alturaRevision
            + lateral * (vehiculo.radius + 0.06f);
        if (Physics.Linecast(inicioLateral, punto + alturaRevision, ~0,
            QueryTriggerInteraction.Ignore))
            return false;

        if (!Physics.Raycast(punto + alturaRevision, Vector3.down, out RaycastHit suelo,
            1.45f, ~0, QueryTriggerInteraction.Ignore)
            || Vector3.Angle(suelo.normal, Vector3.up) > controladorRem.slopeLimit)
            return false;

        Vector3 baseCapsula = suelo.point + Vector3.up * (radio + 0.06f);
        Vector3 topeCapsula = baseCapsula + Vector3.up * (2f * (mitad - radio));
        if (Physics.CheckCapsule(baseCapsula, topeCapsula, radio, ~0, QueryTriggerInteraction.Ignore))
            return false;

        posicion = suelo.point + Vector3.up * (mitad + 0.06f)
            - vehiculo.transform.rotation * controladorRem.center;
        return true;
    }

    private void RestaurarControl(Vector3 posicion, Quaternion rotacion)
    {
        rem.transform.SetPositionAndRotation(posicion, rotacion);
        postura.DevolverControl();
        controladorRem.enabled = true;
        if (restaurarCapsula)
            capsulaRem.enabled = true;
        rem.enabled = true;
        salidaBloqueada = false;
        estado = Estado.APie;
    }

    private void OnDisable()
    {
        ActualizarAudioMotor(false, false);
        visuales?.DetenerPolvo();
        if (rem == null || controladorRem == null || estado == Estado.APie)
            return;

        if (vehiculo != null && (BuscarSalida(1f, out Vector3 salida)
            || BuscarSalida(-1f, out salida)))
            RestaurarControl(salida, vehiculo.transform.rotation);
        else
            RestaurarControl(posicionAntesDeSubir, rotacionAntesDeSubir);
    }

    private void OnGUI()
    {
        if (rem == null || vehiculo == null ||
            (Distrito != null && (Distrito.ExploracionPausada || Distrito.HayInteraccion)))
            return;
        string aviso;
        if (estado == Estado.Conduciendo)
            aviso = salidaBloqueada ? "Busca un lugar libre para bajar"
                : Mathf.Abs(velocidad) < VelocidadParaBajar && vehiculo.isGrounded
                    ? "E · Bajar    S · Reversa"
                    : "S · Reversa    Espacio · Frenar    Shift + W · Impulso";
        else if (estado == Estado.APie && PuedeSubir())
            aviso = "E · Subir al scooter";
        else
            return;

        float ancho = Mathf.Min(410f, Screen.width - 24f);
        GUI.Box(new Rect((Screen.width - ancho) * 0.5f, Screen.height - 66f, ancho, 30f), aviso);
    }

    private static void LeerControles(out bool interactuar, out float marcha, out bool frenar,
        out bool impulso, out float direccion)
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        interactuar = teclado != null && teclado.eKey.wasPressedThisFrame;
        marcha = (teclado != null && teclado.wKey.isPressed ? 1f : 0f)
               - (teclado != null && teclado.sKey.isPressed ? 1f : 0f);
        frenar = teclado != null && teclado.spaceKey.isPressed;
        impulso = teclado != null && (teclado.leftShiftKey.isPressed || teclado.rightShiftKey.isPressed);
        direccion = (teclado != null && teclado.dKey.isPressed ? 1f : 0f)
                  - (teclado != null && teclado.aKey.isPressed ? 1f : 0f);
#else
        interactuar = Input.GetKeyDown(KeyCode.E);
        marcha = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
        frenar = Input.GetKey(KeyCode.Space);
        impulso = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        direccion = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
#endif
    }
}
