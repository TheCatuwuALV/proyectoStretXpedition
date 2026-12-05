using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class MenuDistrito : MonoBehaviour
{
    private enum Fase { Distrito, Inicio, Estudio, Vuelo, Carga, Resumen }
    private const float DuracionVuelo = 2.55f;
    private static readonly Vector3 CentroBarrio = new Vector3(22f, 2.5f, 22f);
    private static readonly Color Celeste = new Color32(132, 224, 255, 255);
    private static DificultadRitmo? siguiente;

    private DistritoMisiones distrito;
    private RemMovimiento rem;
    private Camera camara;
    private CamaraRem seguimiento;
    private GameObject superficie;
    private InterfazRitmo ui;
    private Texture2D logo;
    private Fase fase;
    private DificultadRitmo elegida = DificultadRitmo.Medio;
    private bool hayPartida;
    private bool turnoCompletado;
    private float anguloMenu;
    private bool dibujandoPausa;
    private bool remActivo;
    private bool seguimientoActivo;
    private float escalaGuardada;
    private float fovGuardado;
    private CursorLockMode bloqueoGuardado;
    private bool cursorGuardado;
    private Pose vistaGuardada;
    private Pose partidaVuelo;
    private Pose finVuelo;
    private float relojVuelo;
    private float fovDelVuelo;

    internal bool BloqueaJuego => fase != Fase.Distrito;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarDatos()
    {
        siguiente = null;
    }

    internal void Configurar(DistritoMisiones contexto, RemMovimiento jugador)
    {
        distrito = contexto;
        rem = jugador;
        camara = Camera.main;
        seguimiento = camara != null ? camara.GetComponent<CamaraRem>() : null;
        logo = Resources.Load<Texture2D>("Inicio/StreetXpeditionLogo");
        TomarPausa();
        MostrarBarrio(0f);

        if (siguiente.HasValue)
        {
            elegida = siguiente.Value;
            siguiente = null;
            IniciarVuelo();
        }
        else
        {
            Opciones();
        }
    }

    private void TomarPausa()
    {
        dibujandoPausa = true;
        fase = Fase.Inicio;
        escalaGuardada = Time.timeScale > 0f ? Time.timeScale : 1f;
        cursorGuardado = Cursor.visible;
        bloqueoGuardado = Cursor.lockState;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        remActivo = rem.enabled;
        rem.enabled = false;
        seguimientoActivo = seguimiento != null && seguimiento.enabled;
        if (seguimientoActivo)
            seguimiento.enabled = false;
        if (camara != null)
        {
            vistaGuardada = new Pose(camara.transform.position, camara.transform.rotation);
            fovGuardado = camara.fieldOfView;
        }
    }

    private void MostrarSuperficie()
    {
        if (ui == null)
        {
            superficie = new GameObject("Pantalla de inicio");
            superficie.transform.SetParent(transform, false);
            ui = new InterfazRitmo(superficie.transform);
        }

        superficie.SetActive(true);
    }

    private void PrepararPagina()
    {
        MostrarSuperficie();
        ui.AbrirPagina();
        ui.Grafico<FondoInicioDistrito>("Panel celeste", 0, 0, 1280, 720).raycastTarget = false;
        if (logo != null)
        {
            var dibujo = ui.Grafico<UnityEngine.UI.RawImage>("Logo del juego", 48, 233, 604, 242);
            dibujo.texture = logo;
            dibujo.raycastTarget = false;
        }
        else
        {
            ui.Etiqueta("STREETXPEDITION", 48, 296, 669, 76, 50, Celeste, FontStyle.Bold);
        }
        ui.Etiqueta("MIDNIGHT  DELIVERIES", 57, 471, 500, 37, 21, InterfazRitmo.Texto, FontStyle.Bold);
        if (hayPartida && !turnoCompletado)
            ui.Etiqueta("F1 · Continuar el reparto", 57, 642, 530, 25, 16, Celeste);
    }

    private void Opciones()
    {
        PrepararPagina();
        ui.Etiqueta("MENÚ", 871, 159, 345, 43, 22, Celeste, FontStyle.Bold);
        ui.Caja("Línea del menú", 871, 214, 335, 1, new Color32(115, 215, 255, 104));
        Opcion("Jugar", 249, Dificultades, true);
        Opcion("Instrucciones", 332, Instrucciones, false);
        Opcion("Crea tu propio sonido", 415, AbrirEstudio, false);
    }

    private void Opcion(string texto, float y, System.Action accion, bool principal)
    {
        var boton = ui.Boton(texto, 871, y, 335, 67, accion, principal, Celeste);
        boton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 23;
    }

    private void Dificultades()
    {
        PrepararPagina();
        ui.Etiqueta("Elige la dificultad", 851, 89, 372, 49, 30, Celeste, FontStyle.Bold);
        for (int i = 0; i < 3; i++)
        {
            var modo = (DificultadRitmo)i;
            float y = 159 + i * 103;
            var boton = ui.Boton(ModoDistrito.Nombre(modo), 851, y, 355, 47, () =>
            {
                elegida = modo;
                Dificultades();
            }, elegida == modo, Celeste);
            boton.GetComponentInChildren<UnityEngine.UI.Text>().fontSize = 21;
            ui.Etiqueta(ModoDistrito.Descripcion(modo), 853, y + 47, 351, 31, 14, InterfazRitmo.Texto);
        }

        ui.Boton("Volver", 851, 492, 129, 53, Opciones);
        ui.Boton("Iniciar", 993, 492, 213, 53, LanzarPartida, true, Celeste);
    }

    private void Instrucciones()
    {
        PrepararPagina();
        ui.Etiqueta("Instrucciones", 840, 83, 392, 61, 33, Celeste, FontStyle.Bold);
        string[] titulos = { "A pie", "Scooter", "Entrega", "Ritmo" };
        string[] controles =
        {
            "WASD para moverte · Shift para correr\nMouse para mirar · rueda para acercar y alejar\nM cambia el tamaño del mapa",
            "E sube o baja al parar · A/D gira\nW avanza · S retrocede · Espacio frena\nShift + W impulsa · Choque con auto −5 batería",
            "E recoge y entrega · Evita baches con el frágil\n1 o 2 elige la ruta e inicia el cronómetro\nPasa sobre una batería para recargar",
            "G H K L al cruzar la línea de golpe\nF2 abre el estudio de mapas durante el reparto"
        };

        for (int i = 0; i < titulos.Length; i++)
        {
            float y = 167 + i * 95;
            ui.Etiqueta(titulos[i], 840, y, 385, 28, 18, Celeste, FontStyle.Bold);
            ui.Etiqueta(controles[i], 840, y + 31, 384, 57, 14, InterfazRitmo.Texto);
        }
        ui.Boton("Volver", 840, 573, 165, 48, Opciones);
    }

    private void AbrirEstudio()
    {
        fase = Fase.Estudio;
        superficie.SetActive(false);
        distrito.AbrirEstudioDesdeInicio(() =>
        {
            fase = Fase.Inicio;
            Opciones();
        });
    }

    internal void MostrarResumenTurno(DificultadRitmo modo, TurnoReparto turno,
        int encuentrosGanados, float? bateria)
    {
        turnoCompletado = true;
        TomarPausa();
        fase = Fase.Resumen;
        MostrarSuperficie();
        ui.Pantalla("REPARTO", "Turno completado",
            $"{ModoDistrito.Nombre(modo)}   ·   {turno.RutaFinal} en la última entrega", null);

        MarcaTurno record = RecordDistrito.Registrar(modo, turno, out bool nuevaMarca, out bool errorGuardado);
        DatoDelTurno(42, 184, "Entregas", $"{turno.Entregas} / {TurnoReparto.TotalEntregas}");
        DatoDelTurno(446, 184, "Encuentros ganados", encuentrosGanados.ToString());
        DatoDelTurno(850, 184, "Batería restante",
            bateria.HasValue ? $"{Mathf.CeilToInt(bateria.Value)}%" : "—");
        DatoDelTurno(42, 342, "Paquete frágil", $"{turno.Integridad}%",
            turno.Integridad == 100 ? "Llegó intacto a LUNA" : "Integridad al llegar a LUNA");
        string estadoUrgente = turno.UrgenteATiempo ? "A tiempo" : "Fuera de plazo";
        DatoDelTurno(446, 342, "Última entrega", MarcaTurno.Formato(MarcaTurno.Medir(turno.TiempoUrgente)),
            $"{estadoUrgente} · Límite {HudDistrito.Reloj(turno.LimiteUrgente)}");
        string detalleRecord = errorGuardado ? "No se pudo guardar la marca"
            : record.Existe ? $"Paquete del récord · {record.Integridad}%"
            : "La entrega urgente debe llegar a tiempo";
        DatoDelTurno(850, 342, nuevaMarca ? "Nuevo récord local" : "Récord local",
            record.Existe ? MarcaTurno.Formato(record.Centisegundos) : "—", detalleRecord);

        string tiempoTurno = MarcaTurno.Formato(MarcaTurno.Medir(turno.TiempoTurno));
        ui.Etiqueta($"Tiempo total del turno   {tiempoTurno}", 44, 499, 775, 32, 21, Celeste, FontStyle.Bold);
        ui.Boton("Repetir turno", 42, 551, 224, 57, () =>
        {
            elegida = modo;
            LanzarPartida();
        }, true, Celeste);
        ui.Boton("Volver al inicio", 280, 551, 224, 57, () =>
        {
            fase = Fase.Inicio;
            MostrarBarrio(0f);
            Opciones();
        });
    }

    private void DatoDelTurno(float x, float y, string titulo, string valor, string detalle = null)
    {
        ui.Caja(titulo, x, y, 388, 142, InterfazRitmo.Panel);
        ui.Caja("Acento", x, y, 388, 3, Celeste);
        ui.Etiqueta(titulo, x + 21, y + 12, 346, 28, 18, InterfazRitmo.Gris);
        ui.Etiqueta(valor, x + 20, y + 42, 348, 53, 43, InterfazRitmo.Texto, FontStyle.Bold);
        if (detalle != null)
            ui.Etiqueta(detalle, x + 21, y + 103, 346, 24, 16, InterfazRitmo.Gris);
    }

    private void LanzarPartida()
    {
        if (!hayPartida)
        {
            IniciarVuelo();
            return;
        }

        // Otra partida recarga la escena para reiniciar misión, energía y posiciones.
        var escena = gameObject.scene;
#if !UNITY_EDITOR
        if (escena.buildIndex < 0)
        {
            ui.Etiqueta("La escena no está incluida en este build.", 851, 553, 355, 30,
                14, InterfazRitmo.Rosa);
            return;
        }
#endif
        siguiente = elegida;
        fase = Fase.Carga;
        superficie.SetActive(false);
        Time.timeScale = escalaGuardada;
        dibujandoPausa = false;
#if UNITY_EDITOR
        if (escena.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(escena.path,
                new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadSceneAsync(escena.buildIndex, LoadSceneMode.Single);
    }

    private void IniciarVuelo()
    {
        distrito.PrepararPartida(elegida);
        hayPartida = true;
        fase = Fase.Vuelo;
        if (superficie != null)
            superficie.SetActive(false);

        if (camara == null)
        {
            DevolverControl(false);
            return;
        }

        partidaVuelo = new Pose(camara.transform.position, camara.transform.rotation);
        finVuelo = seguimiento != null ? seguimiento.VistaDeSeguimiento(rem.transform) : vistaGuardada;
        fovDelVuelo = camara.fieldOfView;
        relojVuelo = 0f;
    }

    private void PlanoDeEntrada(float dt)
    {
        relojVuelo += dt;
        float tiempo = Mathf.Clamp01(relojVuelo / DuracionVuelo);
        float t = Mathf.SmoothStep(0f, 1f, tiempo);
        Vector3 p0 = partidaVuelo.position;
        Vector3 p3 = finVuelo.position;
        Vector3 detras = -(finVuelo.rotation * Vector3.forward);
        detras.y = 0f;
        Vector3 p2 = p3 + Vector3.up * 13.5f + detras.normalized * 6.5f;
        Vector3 p1 = Vector3.Lerp(p0, p2, 0.42f) + Vector3.up * 12f;

        float restante = 1f - t;
        Vector3 posicion = restante * restante * restante * p0
            + 3f * restante * restante * t * p1
            + 3f * restante * t * t * p2 + t * t * t * p3;
        Vector3 blanco = Vector3.Lerp(CentroBarrio, rem.transform.position + Vector3.up * 1.45f, t);
        Quaternion apuntar = Quaternion.LookRotation(blanco - posicion);
        Quaternion orientacion = Quaternion.Slerp(apuntar, finVuelo.rotation,
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1f, t)));
        camara.transform.SetPositionAndRotation(posicion, orientacion);
        camara.fieldOfView = Mathf.Lerp(fovDelVuelo, fovGuardado, t);

        if (tiempo >= 1f)
            DevolverControl(false);
    }

    private void MostrarBarrio(float dt)
    {
        if (camara == null)
            return;

        anguloMenu = Mathf.Repeat(anguloMenu + 2.6f * dt, 360f);
        Vector3 recorrido = Quaternion.AngleAxis(anguloMenu, Vector3.up) * new Vector3(67f, 71f, -74f);
        Vector3 posicion = CentroBarrio + recorrido;
        camara.transform.SetPositionAndRotation(posicion, Quaternion.LookRotation(CentroBarrio - posicion));
        camara.fieldOfView = 56f;
    }

    private void DevolverControl(bool reanudar)
    {
        if (superficie != null)
            superficie.SetActive(false);

        if (camara != null)
        {
            Pose vista = reanudar ? vistaGuardada : finVuelo;
            camara.transform.SetPositionAndRotation(vista.position, vista.rotation);
            camara.fieldOfView = fovGuardado;
        }

        if (seguimientoActivo)
            seguimiento.enabled = true;
        rem.enabled = remActivo;
        Time.timeScale = escalaGuardada;
        Cursor.lockState = reanudar ? bloqueoGuardado : CursorLockMode.Locked;
        Cursor.visible = reanudar && cursorGuardado;
        fase = Fase.Distrito;
        dibujandoPausa = false;
    }

    private void Update()
    {
        if (distrito == null || distrito.EnEncuentro)
            return;

        if (fase == Fase.Distrito && MenuPulsado())
        {
            TomarPausa();
            MostrarBarrio(0f);
            Opciones();
        }
        else if (fase == Fase.Inicio)
        {
            if (hayPartida && !turnoCompletado && MenuPulsado())
            {
                DevolverControl(true);
                return;
            }

            ui.ProcesarAccion();
            if (fase == Fase.Inicio)
                MostrarBarrio(Time.unscaledDeltaTime);
        }
        else if (fase == Fase.Resumen)
        {
            ui.ProcesarAccion();
        }
        else if (fase == Fase.Vuelo)
        {
            PlanoDeEntrada(Time.unscaledDeltaTime);
        }
    }

    private static bool MenuPulsado()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F1);
#endif
    }

    private void OnDestroy()
    {
        if (!dibujandoPausa)
            return;

        Time.timeScale = escalaGuardada;
        Cursor.lockState = bloqueoGuardado;
        Cursor.visible = cursorGuardado;
    }
}
