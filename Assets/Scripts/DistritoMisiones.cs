using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-80)]
public sealed class DistritoMisiones : MonoBehaviour
{
    private const float RadioEntrega = 1.85f;
    private const float RadioCruce = 2.45f;
    private const float DistanciaFachada = 7.8f;
    private const float RadioRecarga = 1.15f;
    private static readonly Color Cian = new Color32(65, 245, 229, 255);
    private static readonly Color Rosa = new Color32(255, 87, 172, 255);
    private static readonly Color Ambar = new Color32(255, 196, 93, 255);

    private readonly List<RivalDelDistrito> rivales = new List<RivalDelDistrito>();
    private readonly List<Camera> camarasPausadas = new List<Camera>();
    private readonly List<RecargaDelDistrito> recargas = new List<RecargaDelDistrito>();
    private readonly List<Transform> baches = new List<Transform>();
    private Collider[] collidersDelSuelo = System.Array.Empty<Collider>();
    private RemMovimiento rem;
    private CharacterController controladorRem;
    private CharacterController controladorScooter;
    private SonidosRen sonidos;
    private ScooterConduccion scooter;
    private Transform paquete;
    private Transform marcadorOriginal;
    private TurnoReparto turno;
    private MinimapaDistrito minimapa;
    private MusicaDistrito musica;
    private TraficoDistrito trafico;
    private SenalDelDistrito senalPedido;
    private int encuentrosGanados;
    private int frameInteraccion = -1;
    private string aviso;
    private float hastaAviso;
    private float proximoBache;
    private float inmunidadHasta;
    private float hastaAlerta;
    private string nombreRival;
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
    internal bool HayInteraccion => rem != null && turno != null && turno.PuedeUsarE
        && (scooter == null || scooter.PuedeInteractuar)
        && Cerca(rem.transform.position, turno.Objetivo, RadioEntrega);
    private Color ColorObjetivo => turno.Estado == TurnoReparto.Etapa.Recoger || turno.TieneCruce
        ? Cian : Rosa;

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
        controladorRem = rem.GetComponent<CharacterController>();
        sonidos = rem.GetComponentInChildren<SonidosRen>();
        Transform piso = Buscar(piezas, "Barrio_Colision");
        if (piso != null)
            collidersDelSuelo = piso.GetComponentsInChildren<Collider>(true);
        if (collidersDelSuelo.Length == 0 && Buscar(piezas, "piso") is Transform grupoDelSuelo)
            collidersDelSuelo = grupoDelSuelo.GetComponentsInChildren<Collider>(true);

        var modelo = Buscar(piezas, "Scooter_Electrico_Neon");
        if (modelo != null)
        {
            scooter = modelo.GetComponent<ScooterConduccion>();
            if (scooter == null)
                scooter = modelo.gameObject.AddComponent<ScooterConduccion>();

            scooter.Distrito = this;
            controladorScooter = scooter.RaizFisica.GetComponent<CharacterController>();
            ruedasAnteriores = scooter.PosicionRuedas;
        }

        paquete = Buscar(piezas, "PaqueteReparto_FBX");
        marcadorOriginal = Buscar(piezas, "MarcadorEntrega_FBX");
        Vector3 noche = EntradaDe(piezas, "01_Pequeno_Noche", new Vector3(12f, 0.12f, -12f));
        Vector3 edificio24H = EntradaDe(piezas, "02_Mediano_24H", new Vector3(-32f, 0.12f, 12f));
        Vector3 luna = EntradaDe(piezas, "03_Grande_Luna", new Vector3(56f, 0.12f, 56f),
            Vector3.forward);
        turno = new TurnoReparto(noche, edificio24H, luna,
            new[] { Cruce(-22f, 0f), Cruce(-22f, 20f) },
            new[] { Cruce(-22f, 22f), Cruce(-22f, 44f), Cruce(44f, 44f), Cruce(44f, 63.8f) },
            new[] { Cruce(44f, 63.8f), Cruce(44f, 44f), Cruce(44f, 0f) },
            new[] { Cruce(66f, 66f), Cruce(88f, 66f), Cruce(88f, 0f), Cruce(44f, 0f) });

        senalPedido = new SenalDelDistrito(transform, "Objetivo de entrega", noche, RadioEntrega, Cian);
        ActualizarObjetivo();
        foreach (var pieza in piezas)
        {
            if (pieza.name.StartsWith("BateriaRecogible_FBX", System.StringComparison.Ordinal))
            {
                pieza.position = Suelo(pieza.position);
                recargas.Add(RecargaDelDistrito.Crear(this, pieza, RadioRecarga, Ambar));
            }
            else if (pieza.name.StartsWith("BacheAsfalto_FBX", System.StringComparison.Ordinal))
                baches.Add(pieza);
        }

        Physics.SyncTransforms();
        var calles = new RedCalles(this, rem.transform, scooter != null ? scooter.RaizFisica : null);
        minimapa = new MinimapaDistrito(calles, collidersDelSuelo, piezas, noche, edificio24H, luna);
        PrepararRivales(calles, Buscar(piezas, "Perro_FBX"), Buscar(piezas, "Police_FBX"));
        trafico = gameObject.AddComponent<TraficoDistrito>();
        trafico.Configurar(this, calles, piezas, rem, scooter);
        musica = gameObject.AddComponent<MusicaDistrito>();
        musica.ActualizarRepertorio(BancoRitmo.CargarRepertorio());
        remAnterior = rem.transform.position;
        inmunidadHasta = Time.time + 2f;
        menu = gameObject.AddComponent<MenuDistrito>();
        menu.Configurar(this, rem);
    }

    internal void PrepararPartida(DificultadRitmo modo)
    {
        dificultadDePartida = modo;
        float rapidez = ModoDistrito.VelocidadRival(modo);
        int cantidad = Mathf.Min(rivales.Count, ModoDistrito.CantidadRivales(modo));
        var zonas = new ZonaRitmo[cantidad];
        for (int i = 0; i < cantidad; i++)
            zonas[i] = rivales[i].Zona;
        var pistas = ModoDistrito.SortearPistas(BancoRitmo.CargarRepertorio(), modo, zonas);
        for (int i = 0; i < rivales.Count; i++)
        {
            RivalDelDistrito rival = rivales[i];
            bool activo = i < cantidad;
            rival.ConfigurarPartida(activo, rapidez, activo ? pistas[i] : null);
        }
        trafico.Iniciar(modo);
        remAnterior = rem.transform.position;
        inmunidadHasta = Time.time + 2f;
    }

    private void PrepararRivales(RedCalles calles, Transform perro, Transform policia)
    {
        Transform primero = perro != null ? perro : policia;
        if (primero == null)
            return;

        Transform segundo = perro != null && policia != null ? policia : Instantiate(primero, primero.parent);
        Transform tercero = Instantiate(primero, primero.parent);
        Transform cuarto = Instantiate(primero, primero.parent);
        rivales.Add(new RivalDelDistrito(this, calles, primero, perro == null, Cruce(11f, 0f)));
        rivales.Add(new RivalDelDistrito(this, calles, segundo, policia != null, Cruce(-22f, 11f)));
        rivales.Add(new RivalDelDistrito(this, calles, tercero, perro == null, Cruce(44f, 33f)));
        rivales.Add(new RivalDelDistrito(this, calles, cuarto, perro == null, Cruce(22f, -22f)));
    }

    private static Transform Buscar(List<Transform> piezas, string nombre)
    {
        return piezas.Find(pieza => pieza.name == nombre);
    }

    private Vector3 EntradaDe(List<Transform> piezas, string nombre, Vector3 cerca, Vector3? direccion = null)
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

        Vector3 frente = (edificio != null ? edificio.position : cerca)
            + (direccion ?? (edificio != null ? edificio.forward : Vector3.forward)) * DistanciaFachada;
        return Suelo(frente);
    }

    private Vector3 Cruce(float x, float z)
    {
        return Suelo(new Vector3(x, 0.12f, z));
    }

    internal Vector3 Suelo(Vector3 posicion)
    {
        BuscarApoyo(posicion, out Vector3 apoyo);
        return apoyo;
    }

    internal bool BuscarApoyo(Vector3 posicion, out Vector3 apoyo)
    {
        apoyo = posicion;
        bool haySuelo = false;
        foreach (var collider in collidersDelSuelo)
        {
            if (collider == null || !collider.enabled || collider.isTrigger
                || !collider.gameObject.activeInHierarchy)
                continue;

            Bounds limites = collider.bounds;
            Vector3 min = limites.min;
            Vector3 max = limites.max;
            if (posicion.x < min.x || posicion.x > max.x || posicion.z < min.z || posicion.z > max.z)
                continue;

            // La altura previa del rival no determina dónde empieza el rayo.
            var rayo = new Ray(new Vector3(posicion.x, max.y + 0.25f, posicion.z), Vector3.down);
            if (!collider.Raycast(rayo, out RaycastHit hit, max.y - min.y + 0.5f)
                || hit.normal.y <= 0.65f || (haySuelo && hit.point.y <= apoyo.y))
                continue;

            apoyo.y = hit.point.y;
            haySuelo = true;
        }
        return haySuelo;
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

        turno.ContarTiempo(Time.deltaTime);
        if (PulsoF2())
        {
            IniciarEncuentro(null);
            return;
        }

        Vector3 posicion = rem.transform.position;
        ActualizarBateria();
        ActualizarRuta(posicion);
        if (HayInteraccion && PulsoE())
        {
            frameInteraccion = Time.frameCount;
            AvanzarEntrega();
            if (ExploracionPausada)
                return;
        }

        if (PulsoMapa())
            minimapa.Ampliado = !minimapa.Ampliado;
        Transform recarga = RecargaMasCercana(posicion, out _);
        minimapa.Actualizar(turno, Suelo(posicion), recarga, BateriaBaja);
        senalPedido.Actualizar(Time.time);

        bool puedeEncontrarse = Time.time >= inmunidadHasta;
        foreach (var rival in rivales)
        {
            bool yaSeguia = rival.SigueAlJugador;
            bool contacto = rival.Patrullar(remAnterior, posicion, Time.deltaTime, puedeEncontrarse);

            if (rival.SigueAlJugador)
            {
                if (!yaSeguia)
                    sonidos?.SonarAlertaRival();

                nombreRival = rival.Policia ? "La policía" : "El perro";
                hastaAlerta = Time.time + 0.35f;
            }

            if (contacto)
            {
                IniciarEncuentro(rival);
                break;
            }
        }

        remAnterior = posicion;
    }

    private void LateUpdate()
    {
        foreach (var rival in rivales)
            rival.AlinearModelo();
    }

    private void ActualizarRuta(Vector3 posicion)
    {
        if (turno.Estado == TurnoReparto.Etapa.ElegirRuta)
        {
            if (PulsoRuta(out bool atajo))
            {
                turno.Elegir(atajo, dificultadDePartida);
                ActualizarObjetivo();
            }
        }
        else if (turno.TieneCruce && Mathf.Abs(posicion.y - turno.Objetivo.y) < 2.2f
            && DistanciaAlRecorrido(turno.Objetivo, remAnterior, posicion) <= RadioCruce)
        {
            turno.PasarCruce();
            ActualizarObjetivo();
        }
    }

    private void AvanzarEntrega()
    {
        if (turno.Estado == TurnoReparto.Etapa.Recoger)
        {
            turno.Recoger();
            sonidos?.SonarPaquete();
            if (turno.Estado != TurnoReparto.Etapa.ElegirRuta)
                Mostrar(turno.LlevaFragil ? "Paquete frágil · Evita los baches" : "Paquete recogido");
        }
        else
        {
            bool eraFragil = turno.LlevaFragil;
            turno.Entregar();
            sonidos?.SonarEntrega();
            Mostrar(eraFragil ? $"Paquete entregado · {turno.Integridad}% de integridad"
                : $"Entrega completada · {turno.Entregas}/{TurnoReparto.TotalEntregas}");
        }
        ActualizarObjetivo();

        if (turno.Estado == TurnoReparto.Etapa.Terminado)
            menu.MostrarResumenTurno(dificultadDePartida, turno, encuentrosGanados,
                scooter != null ? scooter.Bateria : (float?)null);
    }

    private void ActualizarObjetivo()
    {
        bool recogiendo = turno.Estado == TurnoReparto.Etapa.Recoger;
        bool entregando = turno.Estado == TurnoReparto.Etapa.Entregar && !turno.TieneCruce;
        if (paquete != null)
        {
            if (recogiendo)
                paquete.position = turno.Objetivo + Vector3.right * 0.45f;
            paquete.gameObject.SetActive(recogiendo);
        }

        if (marcadorOriginal != null)
        {
            if (entregando)
                marcadorOriginal.position = turno.Objetivo;
            marcadorOriginal.gameObject.SetActive(entregando);
        }

        if (turno.TieneObjetivo)
            senalPedido.Mover(turno.Objetivo, ColorObjetivo);
        senalPedido.Mostrar(turno.TieneObjetivo);
    }

    private void ActualizarBateria()
    {
        if (scooter == null)
            return;

        foreach (var recarga in recargas)
            recarga.Actualizar(Time.time);

        Vector3 ruedas = scooter.PosicionRuedas;
        Vector3 avance = Vector3.ProjectOnPlane(ruedas - ruedasAnteriores, Vector3.up);
        if (scooter.EnMarcha && Time.time >= proximoBache && avance.sqrMagnitude > 0.0001f)
        {
            foreach (var bache in baches)
            {
                if (Mathf.Abs(ruedas.y - bache.position.y) >= 0.5f
                    || Cerca(ruedasAnteriores, bache.position, 0.72f)
                    || DistanciaAlRecorrido(bache.position, ruedasAnteriores, ruedas) >= 0.72f)
                    continue;

                var danos = ModoDistrito.Danos(dificultadDePartida);
                int bateriaPerdida = scooter.PasarBache(danos.bache);
                sonidos?.SonarBache();
                proximoBache = Time.time + 0.8f;
                int integridadPerdida = turno.DanarPaquete(danos.paquete);
                MostrarDano("Bache", bateriaPerdida, integridadPerdida);
                break;
            }
        }
        ruedasAnteriores = ruedas;
    }

    internal void IntentarRecargar(RecargaDelDistrito recarga, Collider otro)
    {
        if (scooter == null || ExploracionPausada || !recarga.Disponible || scooter.Bateria > 85f)
            return;

        var jugador = controladorRem != null && controladorRem.enabled ? controladorRem : controladorScooter;
        if (jugador == null || !jugador.enabled || otro != jugador)
            return;

        int bateriaAnterior = Mathf.CeilToInt(scooter.Bateria);
        scooter.CambiarBateria(45f);
        int ganancia = Mathf.CeilToInt(scooter.Bateria) - bateriaAnterior;
        recarga.Consumir();
        sonidos?.SonarRecarga();
        Mostrar($"Batería de repuesto recogida · +{ganancia}%");
    }

    internal void ChoqueConTrafico()
    {
        if (scooter == null || ExploracionPausada)
            return;

        int bateriaPerdida = scooter.PerderBateria(ModoDistrito.Danos(dificultadDePartida).choque);
        sonidos?.SonarBache();
        MostrarDano("Choque con un auto", bateriaPerdida);
    }

    private void MostrarDano(string titulo, int bateria, int integridad = 0)
    {
        if (bateria > 0)
            titulo += $" · −{bateria}% de batería";
        if (integridad > 0)
            titulo += $" · −{integridad}% de integridad";
        Mostrar(titulo);
    }

    private Transform RecargaMasCercana(Vector3 posicion, out float metros)
    {
        Transform cercana = null;
        float menorDistancia = float.PositiveInfinity;
        foreach (var recarga in recargas)
        {
            if (!recarga.Disponible)
                continue;

            Transform modelo = recarga.Modelo;
            float distancia = (modelo.position - posicion).sqrMagnitude;
            if (distancia < menorDistancia)
            {
                cercana = modelo;
                menorDistancia = distancia;
            }
        }
        metros = cercana != null ? Mathf.Sqrt(menorDistancia) : -1f;
        return cercana;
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
        musica.Pausar();
        hastaAlerta = 0f;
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
        ZonaRitmo zona = rival?.Zona ?? ZonaRitmo.Ambos;
        ritmo.Iniciar(zona, VolverAlBarrio, rival?.Pista, dificultadDePartida);
    }

    private void VolverAlBarrio(bool? ganado)
    {
        bool desdeEstudio = rivalActual == null;
        if (ganado == false && !desdeEstudio)
        {
            int bateriaPerdida = scooter != null
                ? scooter.PerderBateria(ModoDistrito.Danos(dificultadDePartida).encuentro) : 0;
            MostrarDano("Encuentro perdido", bateriaPerdida);
        }
        if (ganado == true && !desdeEstudio)
        {
            encuentrosGanados++;
            Mostrar("Encuentro superado");
        }

        rivalActual?.Reubicar(rem.transform.position);
        rivalActual = null;
        inmunidadHasta = Time.time + 4f;
        remAnterior = rem.transform.position;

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
        if (desdeEstudio)
            musica.ActualizarRepertorio(BancoRitmo.CargarRepertorio());
        musica.Continuar();
        var retorno = alSalirDelEstudio;
        alSalirDelEstudio = null;
        retorno?.Invoke();
    }

    private void OnDestroy()
    {
        minimapa?.Liberar();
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
        if (Event.current.type != EventType.Repaint || rem == null || turno == null || ExploracionPausada)
            return;

        bool recogiendo = turno.Estado == TurnoReparto.Etapa.Recoger;
        bool eligiendo = turno.Estado == TurnoReparto.Etapa.ElegirRuta;
        string objetivo = eligiendo ? "Elige la ruta a NOCHE" : recogiendo
            ? $"Recoge en {turno.NombreObjetivo}" : turno.TieneCruce
                ? $"Siguiente punto · {turno.NombreObjetivo}"
                : $"Entrega en {turno.NombreObjetivo}";
        Color acento = ColorObjetivo;
        HudDistrito.Objetivo(objetivo, turno.Entregas, acento, turno.TieneObjetivo
            ? Vector3.Distance(rem.transform.position, turno.Objetivo) : -1f);
        HudDistrito.Caja(new Rect(16f, 79f, 148f, 24f), HudDistrito.Fondo);
        HudDistrito.Escribir(new Rect(25f, 79f, 134f, 24f), "F2 · Estudio de ritmo",
            HudDistrito.Secundario, 12);
        HudDistrito.Caja(new Rect(171f, 79f, 106f, 24f), HudDistrito.Fondo);
        HudDistrito.Escribir(new Rect(180f, 79f, 94f, 24f), "F1 · Inicio",
            HudDistrito.Secundario, 12);

        Transform recarga = RecargaMasCercana(rem.transform.position, out float metros);
        if (scooter != null)
            HudDistrito.Bateria(scooter.Bateria, metros);

        if (turno.LlevaFragil)
            HudDistrito.PaqueteFragil(turno.Integridad);
        if (turno.LlevaUrgente)
            HudDistrito.Cronometro(turno);

        var camara = Camera.main;
        if (camara != null && !minimapa.Ampliado && !eligiendo)
        {
            if (BateriaBaja && recarga != null)
                HudDistrito.Destino(camara, recarga.position, "RECARGA", Ambar);
            else if (turno.TieneObjetivo)
                HudDistrito.Destino(camara, turno.Objetivo, turno.NombreObjetivo.ToUpperInvariant(), acento);
        }

        minimapa.Dibujar(turno, rem.transform, recarga, BateriaBaja);
        if (eligiendo)
            HudDistrito.ElegirRuta(turno, dificultadDePartida);
        else
        {
            if (HayInteraccion)
                HudDistrito.Pie(recogiendo ? "E · Recoger paquete" : "E · Entregar paquete", acento);
            if (Time.time < hastaAviso)
                HudDistrito.Aviso(aviso);
        }

        if (Time.time < hastaAlerta)
            HudDistrito.AlertaRival(nombreRival, Ambar);
    }

    private bool BateriaBaja => scooter != null && scooter.Bateria <= 25f;

    private static bool PulsoMapa()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.M);
#endif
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

    private static bool PulsoRuta(out bool atajo)
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        atajo = teclado != null && (teclado.digit1Key.wasPressedThisFrame
            || teclado.numpad1Key.wasPressedThisFrame);
        return atajo || (teclado != null && (teclado.digit2Key.wasPressedThisFrame
            || teclado.numpad2Key.wasPressedThisFrame));
#else
        atajo = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        return atajo || Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
#endif
    }
}
