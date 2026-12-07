using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class EditorMapaRitmo
{
    private readonly InterfazRitmo ui;
    private readonly AudioSource audio;
    private readonly CancionRitmo cancion;
    private readonly Action biblioteca;
    private readonly Action salir;
    private readonly Action<MapaRitmo> probar;
    private readonly AudioClip clip;
    private MapaRitmo mapa;
    private float[] onda;
    private float cursor;
    private float izquierda;
    private float zoom = 10f;
    private bool reproduciendo;
    private bool cambios;
    private double comienzoVista;
    private float cursorAlReproducir;
    private LienzoRitmico lienzo;
    private Slider barra;
    private InputField campoInicio;
    private InputField campoFin;
    private InputField campoCursor;
    private Text estado;
    private Text rango;
    private Text contador;
    private Button botonPrueba;
    private Text textoVista;

    public EditorMapaRitmo(InterfazRitmo ui, AudioSource audio, CancionRitmo cancion,
        DificultadRitmo dificultad, Action biblioteca, Action salir, Action<MapaRitmo> probar)
    {
        this.ui = ui;
        this.audio = audio;
        this.cancion = cancion;
        this.biblioteca = biblioteca;
        this.salir = salir;
        this.probar = probar;
        clip = audio.clip;
        mapa = cancion.Preparar(dificultad);
        cursor = mapa.inicio;
        izquierda = Mathf.Max(0f, cursor - 0.7f);
    }

    public void Mostrar()
    {
        ui.Pantalla("ESTUDIO", "Editor de mapas", cancion.titulo + "   ·   " + Tiempo(clip.length),
            () => SalirGuardando(salir));

        ui.Etiqueta("Dificultad", 42, 174, 100, 34, 16, InterfazRitmo.Gris);
        for (int i = 0; i < 3; i++)
        {
            var nivel = (DificultadRitmo)i;
            ui.Boton(Nivel(nivel), 147 + i * 112, 174, 104, 34,
                () => CambiarDificultad(nivel), mapa.dificultad == nivel);
        }

        ui.Etiqueta("Encuentro", 664, 174, 100, 34, 16, InterfazRitmo.Gris);
        for (int i = 0; i < 3; i++)
        {
            var zona = (ZonaRitmo)i;
            ui.Boton(Encuentro(zona), 773 + i * 155, 174, 146, 34, () =>
            {
                mapa.encuentro = zona;
                cambios = true;
                DetenerVista();
                Mostrar();
            }, mapa.encuentro == zona);
        }

        ui.Etiqueta("Inicio", 42, 226, 62, 36, 16, InterfazRitmo.Gris);
        campoInicio = ui.Campo(Tiempo(mapa.inicio), 105, 226, 124, v => LeerLimite(v, true));
        ui.Boton("Fijar aquí", 236, 226, 106, 36, () => CambiarLimite(cursor, true));
        ui.Etiqueta("Fin", 362, 226, 46, 36, 16, InterfazRitmo.Gris);
        campoFin = ui.Campo(Tiempo(mapa.fin), 410, 226, 124, v => LeerLimite(v, false));
        ui.Boton("Fijar aquí", 541, 226, 106, 36, () => CambiarLimite(cursor, false));
        var previa = ui.Boton(reproduciendo ? "Pausar" : "Reproducir", 732, 226, 143, 36, AlternarVista);
        textoVista = previa.GetComponentInChildren<Text>();
        ui.Boton("Desde inicio", 884, 226, 149, 36, () => IniciarVista(mapa.inicio));
        ui.Boton("Vista " + Ventana.ToString("0.#", CultureInfo.InvariantCulture) + " s",
            1042, 226, 196, 36, CambiarZoom);

        barra = ui.Barra(42, 278, 1039, v => IrA(v * clip.length));
        campoCursor = ui.Campo(Tiempo(cursor), 1095, 272, 143, v =>
        {
            if (Interpretar(v, out float segundos))
                IrA(segundos);
            campoCursor.SetTextWithoutNotify(Tiempo(cursor));
        });
        rango = ui.Etiqueta("", 42, 301, 850, 19, 13, InterfazRitmo.Gris);
        lienzo = ui.Grafico<LienzoRitmico>("Línea de tiempo", 42, 326, 1196, 251);
        if (onda == null)
            onda = Muestrear(clip);
        lienzo.Configurar(mapa, onda, clip.length, IrA, EditarNota, QuitarNota);
        for (int carril = 0; carril < 4; carril++)
            ui.Etiqueta(InterfazRitmo.Teclas[carril], 58, 326 + LienzoRitmico.InicioPista
                + LienzoRitmico.PistaAltura * carril, 32, LienzoRitmico.PistaAltura, 19,
                InterfazRitmo.Carriles[carril], FontStyle.Bold, TextAnchor.MiddleCenter);

        ui.Etiqueta("Clic para poner · Arrastra para mover · Clic derecho para borrar · G H K L para grabar",
            42, 584, 960, 31, 15, InterfazRitmo.Gris);
        contador = ui.Etiqueta("", 992, 584, 246, 31, 15, InterfazRitmo.Cian,
            FontStyle.Bold, TextAnchor.MiddleRight);
        ui.Boton("Mis canciones", 42, 636, 168, 42, () => SalirGuardando(biblioteca));
        estado = ui.Etiqueta("", 226, 636, 650, 42, 15, InterfazRitmo.Gris);
        ui.Boton("Guardar", 884, 636, 142, 42, () => Guardar());
        botonPrueba = ui.Boton("Probar mapa", 1037, 636, 201, 42, Probar, true);
        Notificar(cambios ? "Cambios por guardar" : "");
        ActualizarVista();
    }

    public void Actualizar(int entradas)
    {
        if (reproduciendo)
        {
            if (AudioSettings.dspTime >= comienzoVista)
            {
                cursor = Mathf.Min(mapa.fin,
                    cursorAlReproducir + (float)(AudioSettings.dspTime - comienzoVista));
                if (cursor >= mapa.fin)
                    DetenerVista();
                ActualizarVista();
            }
        }

        if (entradas == 0)
            return;
        GameObject seleccionado = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (seleccionado != null && seleccionado.TryGetComponent(out InputField campo) && campo.isFocused)
            return;
        if (!mapa.Contiene(cursor))
        {
            Notificar("Mueve el cursor dentro del tramo para agregar notas.");
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            if ((entradas & (1 << i)) != 0 && !mapa.notas.Exists(n =>
                n.carril == i && Mathf.Abs(n.segundo - cursor) < 0.012f))
                EditarNota(new NotaRitmo(), i, cursor);
        }
    }

    private float Ventana => Mathf.Min(clip.length, zoom);

    private void ActualizarVista()
    {
        float ventana = Ventana;
        if (cursor < izquierda || cursor > izquierda + ventana * 0.93f)
            izquierda = Mathf.Clamp(cursor - ventana * 0.2f, 0f, Mathf.Max(0f, clip.length - ventana));
        else
            izquierda = Mathf.Clamp(izquierda, 0f, Mathf.Max(0f, clip.length - ventana));
        lienzo.Vista(izquierda, ventana, cursor);
        rango.text = Tiempo(izquierda) + "    →    " + Tiempo(izquierda + ventana);
        barra.SetValueWithoutNotify(cursor / clip.length);
        if (!campoCursor.isFocused)
            campoCursor.SetTextWithoutNotify(Tiempo(cursor));

        int jugables = mapa.CantidadJugable;
        contador.text = jugables + (jugables == 1 ? " nota en el tramo" : " notas en el tramo");
        botonPrueba.interactable = jugables > 0;
    }

    private void EditarNota(NotaRitmo nota, int carril, float t)
    {
        float segundo = Mathf.Clamp(Mathf.Round(t * 1000f) / 1000f, mapa.inicio,
            Mathf.Max(mapa.inicio, mapa.fin - 0.001f));
        if (mapa.notas.Exists(n => n != nota && n.carril == carril
            && Mathf.Abs(n.segundo - segundo) < 0.002f))
            return;

        if (!mapa.notas.Contains(nota))
            mapa.notas.Add(nota);
        if (!cancion.mapas.Contains(mapa))
            cancion.mapas.Add(mapa);
        nota.carril = carril;
        nota.segundo = segundo;
        cambios = true;
        Notificar("Cambios por guardar");
        ActualizarVista();
    }

    private void QuitarNota(NotaRitmo nota)
    {
        if (!mapa.notas.Remove(nota))
            return;

        bool vacio = mapa.notas.Count == 0;
        if (vacio)
            cancion.mapas.Remove(mapa);

        cambios = true;
        Notificar(vacio ? "Guarda para quitar este mapa vacío" : "Cambios por guardar");
        ActualizarVista();
    }

    private void LeerLimite(string v, bool inicio)
    {
        if (Interpretar(v, out float t))
            CambiarLimite(t, inicio);
        else
        {
            Notificar("Usa segundos o un tiempo en formato 0:00.000.");
            campoInicio.SetTextWithoutNotify(Tiempo(mapa.inicio));
            campoFin.SetTextWithoutNotify(Tiempo(mapa.fin));
        }
    }

    private void CambiarLimite(float t, bool inicio)
    {
        float minimo = Mathf.Min(0.1f, clip.length);
        if (inicio)
            mapa.inicio = Mathf.Clamp(t, 0f, mapa.fin - minimo);
        else
            mapa.fin = Mathf.Clamp(t, mapa.inicio + minimo, clip.length);
        campoInicio.SetTextWithoutNotify(Tiempo(mapa.inicio));
        campoFin.SetTextWithoutNotify(Tiempo(mapa.fin));
        cambios = true;
        Notificar("Cambios por guardar");
        ActualizarVista();
    }

    private void CambiarDificultad(DificultadRitmo dificultad)
    {
        if (mapa.dificultad == dificultad)
            return;
        DetenerVista();
        mapa = cancion.Preparar(dificultad);
        cursor = mapa.inicio;
        izquierda = Mathf.Max(0, cursor - 0.6f);
        Mostrar();
    }

    private void CambiarZoom()
    {
        zoom = zoom == 4f ? 10f : zoom == 10f ? 24f : zoom == 24f ? 50f : 4f;
        izquierda = Mathf.Max(0f, cursor - Ventana * 0.37f);
        Mostrar();
    }

    private void IrA(float t)
    {
        bool seguir = reproduciendo;
        DetenerVista();
        cursor = Mathf.Clamp(t, 0f, clip.length);
        if (seguir && mapa.Contiene(cursor))
            IniciarVista(cursor);
        else
            ActualizarVista();
    }

    private void AlternarVista()
    {
        if (reproduciendo)
            DetenerVista();
        else
            IniciarVista(mapa.Contiene(cursor) ? cursor : mapa.inicio);
    }

    private void IniciarVista(float t)
    {
        DetenerVista();
        cursor = t;
        int muestra = Mathf.Clamp(Mathf.RoundToInt(t * clip.frequency), 0, clip.samples - 1);
        cursorAlReproducir = muestra / (float)clip.frequency;
        comienzoVista = AudioSettings.dspTime + 0.09;
        audio.timeSamples = muestra;
        audio.PlayScheduled(comienzoVista);
        audio.SetScheduledEndTime(comienzoVista + mapa.fin - cursorAlReproducir);
        reproduciendo = true;
        textoVista.text = "Pausar";
        ActualizarVista();
    }

    private void DetenerVista()
    {
        audio.Stop();
        reproduciendo = false;
        if (textoVista != null)
            textoVista.text = "Reproducir";
    }

    private void Probar()
    {
        DetenerVista();
        probar(mapa);
    }

    private void SalirGuardando(Action siguiente)
    {
        DetenerVista();
        if (!cambios || Guardar())
            siguiente();
    }

    private bool Guardar()
    {
        try
        {
            foreach (var item in cancion.mapas)
                item.Ordenar();
            BancoRitmo.Guardar(cancion);
            cambios = false;
            Notificar(mapa.notas.Count == 0 ? "Guardado · Sin mapa en esta dificultad"
                : mapa.CantidadJugable > 0 ? "Guardado · Disponible para la próxima partida"
                : "Guardado · Agrega notas al tramo para usarlo en partida");
            return true;
        }
        catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
        {
            Notificar("No se pudo guardar. Revisa el espacio y los permisos.");
            return false;
        }
    }

    private void Notificar(string texto)
    {
        estado.text = texto;
    }

    internal static string Nivel(DificultadRitmo nivel)
    {
        return ModoDistrito.Nombre(nivel);
    }

    internal static string Encuentro(ZonaRitmo zona)
    {
        return zona == ZonaRitmo.Ambos ? "Ambos" : zona == ZonaRitmo.Perro ? "Perro" : "Policía";
    }

    internal static string Tiempo(float s)
    {
        int ms = Mathf.RoundToInt(Mathf.Max(0f, s) * 1000f);
        return $"{ms / 60000}:{ms / 1000 % 60:00}.{ms % 1000:000}";
    }

    internal static bool Interpretar(string valor, out float resultado)
    {
        float minutos = 0f;
        string[] piezas = valor.Trim().Replace(',', '.').Split(':');
        resultado = 0f;
        if (piezas.Length > 2 || (piezas.Length == 2 && !float.TryParse(piezas[0],
            NumberStyles.None, CultureInfo.InvariantCulture, out minutos)))
            return false;
        if (!float.TryParse(piezas[piezas.Length - 1], NumberStyles.Float,
            CultureInfo.InvariantCulture, out float segundos))
            return false;
        resultado = minutos * 60f + segundos;
        return resultado >= 0f && !float.IsInfinity(resultado);
    }

    private static float[] Muestrear(AudioClip clip)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (ArchivosDelEstudioWeb.ObtenerOnda(clip, out float[] ondaWeb))
            return ondaWeb;
#endif
        var picos = new float[Mathf.Clamp(clip.samples / 512, 24, 1300)];
        int cantidad = Mathf.Min(clip.samples, 384);
        var datos = new float[cantidad * clip.channels];
        for (int i = 0; i < picos.Length; i++)
        {
            int desde = (int)((long)i * clip.samples / picos.Length);
            desde = Mathf.Min(clip.samples - cantidad, desde);
            if (!clip.GetData(datos, desde))
                return null;
            float pico = 0f;
            foreach (float dato in datos)
                pico = Mathf.Max(pico, Mathf.Abs(dato));
            picos[i] = Mathf.Clamp01(pico);
        }
        return picos;
    }
}
