using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-80)]
public sealed class DistritoMisiones : MonoBehaviour
{
    private enum Pedido { PorRecoger, EnRuta, Entregado }

    private const float RadioEntrega = 1.85f;
    private static readonly Color Cian = new Color32(65, 245, 229, 255);
    private static readonly Color Rosa = new Color32(255, 87, 172, 255);
    private static readonly Color Ambar = new Color32(255, 196, 93, 255);

    private readonly List<RivalDelDistrito> rivales = new List<RivalDelDistrito>();
    private readonly List<Camera> camarasPausadas = new List<Camera>();
    private RemMovimiento rem;
    private ScooterConduccion scooter;
    private Transform paquete;
    private Transform marcadorOriginal;
    private Transform recarga;
    private Transform bache;
    private Vector3 origen;
    private Vector3 destino;
    private SenalDelDistrito senalPedido;
    private SenalDelDistrito senalCarga;
    private Pedido estado;
    private int entregas;
    private int frameInteraccion = -1;
    private string aviso;
    private float hastaAviso;
    private float reapareceRecarga;
    private float proximoBache;
    private float inmunidadHasta;
    private bool enBache;
    private Vector3 ruedasAnteriores;
    private Vector3 remAnterior;

    private EncuentroRitmico ritmo;
    private bool enEncuentro;
    private Scene escenaRitmica;
    private CamaraRem camaraDeRem;
    private bool moverAlRegreso;
    private float escalaAnterior;
    private CursorLockMode bloqueoAnterior;
    private bool cursorAnterior;
    private RivalDelDistrito rivalActual;
    private MenuDistrito menu;
    private System.Action alSalirDelEstudio;
    private DificultadRitmo dificultadDePartida;

    internal bool EnEncuentro => enEncuentro;
    internal bool ExploracionPausada => EnEncuentro || (menu != null && menu.BloqueaJuego);
    internal bool InteraccionUsada => frameInteraccion == Time.frameCount;
    internal bool HayInteraccion => rem != null && estado != Pedido.Entregado
        && (scooter == null || scooter.PuedeInteractuar)
        && Cerca(rem.transform.position, Objetivo, RadioEntrega);
    private Vector3 Objetivo => estado == Pedido.PorRecoger ? origen : destino;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= Instalar;
        SceneManager.sceneLoaded += Instalar;
        Instalar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void Instalar(Scene escena, LoadSceneMode modo)
    {
        if (!escena.isLoaded || escena.name != "SampleScene")
            return;

        var piezas = new List<Transform>();
        RemMovimiento jugador = null;
        foreach (var raiz in escena.GetRootGameObjects())
        {
            if (raiz.TryGetComponent(out DistritoMisiones _))
                return;

            if (jugador == null)
                jugador = raiz.GetComponentInChildren<RemMovimiento>();

            piezas.AddRange(raiz.GetComponentsInChildren<Transform>(true));
        }

        if (jugador == null)
            return;

        var obj = new GameObject("Distrito - Entregas y encuentros");
        SceneManager.MoveGameObjectToScene(obj, escena);
        obj.AddComponent<DistritoMisiones>().Preparar(jugador, piezas);
    }

    private void Preparar(RemMovimiento jugador, List<Transform> piezas)
    {
        rem = jugador;
        var modelo = Buscar(piezas, "Scooter_Electrico_Neon");
        if (modelo != null)
        {
            scooter = modelo.GetComponent<ScooterConduccion>();
            if (scooter == null)
                scooter = modelo.gameObject.AddComponent<ScooterConduccion>();

            scooter.Distrito = this;
            ruedasAnteriores = scooter.PosicionRuedas;
        }

        paquete = Buscar(piezas, "PaqueteReparto_FBX");
        marcadorOriginal = Buscar(piezas, "MarcadorEntrega_FBX");
        recarga = Buscar(piezas, "BateriaRecogible_FBX");
        bache = Buscar(piezas, "BacheAsfalto_FBX");
        origen = EntradaDe(piezas, "01_Pequeno_Noche", new Vector3(12f, 0.12f, -12f));
        destino = EntradaDe(piezas, "02_Mediano_24H", new Vector3(-32f, 0.12f, 12f));

        if (paquete != null)
            paquete.position = origen + Vector3.right * 0.45f;
        if (marcadorOriginal != null)
        {
            marcadorOriginal.position = destino;
            marcadorOriginal.gameObject.SetActive(false);
        }

        senalPedido = new SenalDelDistrito(transform, "Objetivo de entrega", origen, RadioEntrega, Cian);
        if (recarga != null)
        {
            recarga.position = Suelo(new Vector3(-3.8f, 0.12f, 6.5f));
            senalCarga = new SenalDelDistrito(transform, "Recarga de batería", recarga.position, 1.15f, Ambar);
        }

        AgregarRival(Buscar(piezas, "Perro_FBX"), false, new Vector3(6.9f, 0.12f, 4.4f),
            new Vector3(2.6f, 0f, 0.9f));
        AgregarRival(Buscar(piezas, "Police_FBX"), true, new Vector3(-22f, 0.12f, 9.4f),
            new Vector3(3.8f, 0f, 0f));
        remAnterior = rem.transform.position;
        inmunidadHasta = Time.time + 2f;
        menu = gameObject.AddComponent<MenuDistrito>();
        menu.Configurar(this, rem);
    }

    internal void PrepararPartida(DificultadRitmo modo)
    {
        dificultadDePartida = modo;
        float rapidez = ModoDistrito.VelocidadRival(modo);
        List<CancionRitmo> pistas = ModoDistrito.SortearCanciones();
        for (int i = 0; i < rivales.Count; i++)
        {
            CancionRitmo pista = pistas.Count > 0 ? pistas[i % pistas.Count] : null;
            rivales[i].ConfigurarPartida(rapidez, pista);
        }
        remAnterior = rem.transform.position;
        inmunidadHasta = Time.time + 2f;
    }

    private void AgregarRival(Transform modelo, bool policia, Vector3 zona, Vector3 patrulla)
    {
        if (modelo != null)
            rivales.Add(new RivalDelDistrito(modelo, policia, Suelo(zona), patrulla));
    }

    private static Transform Buscar(List<Transform> piezas, string nombre)
    {
        return piezas.Find(pieza => pieza.name == nombre);
    }

    private static Vector3 EntradaDe(List<Transform> piezas, string nombre, Vector3 cerca)
    {
        // El barrio reutiliza los mismos edificios. Elegimos la instancia de esa manzana.
        Transform edificio = null;
        float mejor = float.PositiveInfinity;
        foreach (var pieza in piezas)
        {
            if (!pieza.name.StartsWith(nombre, System.StringComparison.Ordinal))
                continue;
            float distancia = (pieza.position - cerca).sqrMagnitude;
            if (distancia < mejor)
            {
                edificio = pieza;
                mejor = distancia;
            }
        }

        Vector3 frente = edificio != null ? edificio.position + edificio.forward * 4.8f
            : cerca + Vector3.forward * 4.8f;
        return Suelo(frente);
    }

    internal static Vector3 Suelo(Vector3 posicion)
    {
        if (Physics.Raycast(posicion + Vector3.up * 2f, Vector3.down, out RaycastHit piso,
            3f, ~0, QueryTriggerInteraction.Ignore) && piso.normal.y > 0.65f)
            posicion.y = piso.point.y;

        return posicion;
    }

    private static bool Cerca(Vector3 jugador, Vector3 punto, float radio)
    {
        return Mathf.Abs(jugador.y - punto.y) < 2.2f
            && Vector3.ProjectOnPlane(jugador - punto, Vector3.up).sqrMagnitude <= radio * radio;
    }

    internal static float DistanciaAlRecorrido(Vector3 punto, Vector3 inicio, Vector3 final)
    {
        Vector3 segmento = Vector3.ProjectOnPlane(final - inicio, Vector3.up);
        Vector3 desplazamiento = Vector3.ProjectOnPlane(punto - inicio, Vector3.up);
        float longitud = segmento.sqrMagnitude;
        float t = longitud > 0.0001f
            ? Mathf.Clamp01(Vector3.Dot(desplazamiento, segmento) / longitud) : 0f;
        return (desplazamiento - segmento * t).magnitude;
    }

    private void Update()
    {
        if (rem == null || ExploracionPausada)
            return;

        if (PulsoF2())
        {
            IniciarEncuentro(null);
            return;
        }

        Vector3 posicion = rem.transform.position;
        if (HayInteraccion && PulsoE())
        {
            frameInteraccion = Time.frameCount;
            AvanzarEntrega();
        }

        ActualizarBateria(posicion);
        senalPedido.Actualizar(Time.time);

        bool puedeEncontrarse = Time.time >= inmunidadHasta;
        foreach (var rival in rivales)
        {
            rival.Patrullar(posicion, Time.deltaTime, puedeEncontrarse);
            if (puedeEncontrarse && rival.Toca(remAnterior, posicion))
            {
                IniciarEncuentro(rival);
                break;
            }
        }

        remAnterior = posicion;
    }

    private void AvanzarEntrega()
    {
        if (estado == Pedido.PorRecoger)
        {
            estado = Pedido.EnRuta;
            if (paquete != null)
                paquete.gameObject.SetActive(false);
            if (marcadorOriginal != null)
                marcadorOriginal.gameObject.SetActive(true);
            senalPedido.Mover(destino, Rosa);
            Mostrar("Paquete recogido");
        }
        else if (estado == Pedido.EnRuta)
        {
            estado = Pedido.Entregado;
            entregas++;
            senalPedido.Mostrar(false);
            if (marcadorOriginal != null)
                marcadorOriginal.gameObject.SetActive(false);
            Mostrar("Entrega completada");
        }
    }

    private void ActualizarBateria(Vector3 posicion)
    {
        if (scooter == null)
            return;

        if (recarga != null)
        {
            if (!recarga.gameObject.activeSelf && Time.time >= reapareceRecarga)
            {
                recarga.gameObject.SetActive(true);
                senalCarga.Mostrar(true);
            }

            if (recarga.gameObject.activeSelf && scooter.Bateria <= 85f &&
                Cerca(posicion, recarga.position, 1.15f))
            {
                scooter.CambiarBateria(45f);
                recarga.gameObject.SetActive(false);
                senalCarga.Mostrar(false);
                reapareceRecarga = Time.time + 16f;
                Mostrar("Batería de repuesto recogida");
            }

            senalCarga.Actualizar(Time.time);
        }

        Vector3 ruedas = scooter.PosicionRuedas;
        if (bache != null && scooter.EnMarcha)
        {
            Vector3 avance = Vector3.ProjectOnPlane(ruedas - ruedasAnteriores, Vector3.up);
            if (!enBache && Time.time >= proximoBache && avance.sqrMagnitude > 0.0001f
                && DistanciaAlRecorrido(bache.position, ruedasAnteriores, ruedas) < 0.72f)
            {
                scooter.PasarBache();
                proximoBache = Time.time + 0.8f;
                Mostrar("Bache · −8% de batería");
            }
        }

        enBache = bache != null && Cerca(ruedas, bache.position, 0.72f);
        ruedasAnteriores = ruedas;
    }

    internal void AbrirEstudioDesdeInicio(System.Action retorno)
    {
        alSalirDelEstudio = retorno;
        IniciarEncuentro(null);
    }

    private void IniciarEncuentro(RivalDelDistrito rival)
    {
        enEncuentro = true;
        rivalActual = rival;
        scooter?.DetenerParaEncuentro();
        moverAlRegreso = rem.enabled;
        rem.enabled = false;
        camaraDeRem = Camera.main != null ? Camera.main.GetComponent<CamaraRem>() : null;
        if (camaraDeRem != null && !camaraDeRem.enabled)
            camaraDeRem = null;
        if (camaraDeRem != null)
            camaraDeRem.enabled = false;

        foreach (var raiz in gameObject.scene.GetRootGameObjects())
        {
            foreach (var camara in raiz.GetComponentsInChildren<Camera>())
            {
                if (!camara.enabled)
                    continue;
                camarasPausadas.Add(camara);
                camara.enabled = false;
            }
        }

        escalaAnterior = Time.timeScale;
        bloqueoAnterior = Cursor.lockState;
        cursorAnterior = Cursor.visible;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        escenaRitmica = SceneManager.CreateScene("EncuentroRitmico");
        var escenario = new GameObject("Encuentro de ritmo");
        SceneManager.MoveGameObjectToScene(escenario, escenaRitmica);
        SceneManager.SetActiveScene(escenaRitmica);
        ritmo = escenario.AddComponent<EncuentroRitmico>();
        ZonaRitmo zona = rival == null ? ZonaRitmo.Ambos
            : rival.Policia ? ZonaRitmo.Policia : ZonaRitmo.Perro;
        ritmo.Iniciar(zona, VolverAlBarrio, rival?.Pista, dificultadDePartida);
    }

    private void VolverAlBarrio(bool? ganado)
    {
        if (ganado == false && scooter != null)
            scooter.CambiarBateria(-20f);

        rivalActual?.Reubicar();
        inmunidadHasta = Time.time + 4f;
        remAnterior = rem.transform.position;
        if (ganado.HasValue)
            Mostrar(ganado.Value ? "Encuentro superado" : "Encuentro perdido · −20% de batería");

        ritmo.gameObject.SetActive(false);
        ritmo = null;
        enEncuentro = false;
        SceneManager.SetActiveScene(gameObject.scene);
        SceneManager.UnloadSceneAsync(escenaRitmica);
        foreach (Camera camara in camarasPausadas)
        {
            if (camara != null)
                camara.enabled = true;
        }
        camarasPausadas.Clear();
        if (camaraDeRem != null)
            camaraDeRem.enabled = true;

        rem.enabled = moverAlRegreso;
        Time.timeScale = escalaAnterior;
        Cursor.lockState = bloqueoAnterior;
        Cursor.visible = cursorAnterior;
        var retorno = alSalirDelEstudio;
        alSalirDelEstudio = null;
        retorno?.Invoke();
    }

    private void OnDestroy()
    {
        if (enEncuentro && alSalirDelEstudio == null)
        {
            Time.timeScale = escalaAnterior;
            Cursor.lockState = bloqueoAnterior;
            Cursor.visible = cursorAnterior;
        }
    }

    private void Mostrar(string texto)
    {
        aviso = texto;
        hastaAviso = Time.time + 3f;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || rem == null || ExploracionPausada)
            return;

        string objetivo = estado == Pedido.PorRecoger ? "Recoge el paquete en NOCHE"
            : estado == Pedido.EnRuta ? "Lleva el paquete a 24H" : "Entrega completada";
        Color acento = estado == Pedido.EnRuta ? Rosa : Cian;
        HudDistrito.Objetivo(objetivo, entregas, acento,
            estado == Pedido.Entregado ? -1f : Vector3.Distance(rem.transform.position, Objetivo));
        HudDistrito.Caja(new Rect(16f, 79f, 148f, 24f), HudDistrito.Fondo);
        HudDistrito.Escribir(new Rect(25f, 79f, 134f, 24f), "F2 · Estudio de ritmo",
            HudDistrito.Secundario, 12);
        HudDistrito.Caja(new Rect(171f, 79f, 106f, 24f), HudDistrito.Fondo);
        HudDistrito.Escribir(new Rect(180f, 79f, 94f, 24f), "F1 · Inicio",
            HudDistrito.Secundario, 12);

        if (scooter != null)
        {
            bool cargaDisponible = recarga != null && recarga.gameObject.activeSelf;
            float metros = cargaDisponible ? Vector3.Distance(rem.transform.position, recarga.position) : -1f;
            HudDistrito.Bateria(scooter.Bateria, metros);
        }

        if (HayInteraccion)
            HudDistrito.Pie(estado == Pedido.PorRecoger ? "E · Recoger paquete" : "E · Entregar paquete", acento);
        if (Time.time < hastaAviso)
            HudDistrito.Aviso(aviso);

        var camara = Camera.main;
        if (camara == null)
            return;

        if (scooter != null && scooter.Bateria <= 25f && recarga != null && recarga.gameObject.activeSelf)
            HudDistrito.Destino(camara, recarga.position, "RECARGA", Ambar);
        else if (estado != Pedido.Entregado)
            HudDistrito.Destino(camara, Objetivo, estado == Pedido.PorRecoger ? "NOCHE" : "24H", acento);
    }

    private static bool PulsoE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    private static bool PulsoF2()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F2);
#endif
    }
}
