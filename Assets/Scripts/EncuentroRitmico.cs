using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class EncuentroRitmico : MonoBehaviour
{
    private const int TamanoPagina = 7;
    private InterfazRitmo ui;
    private Camera camara;
    private AudioSource audio;
    private AudioClip audioLocal;
    private List<CancionRitmo> canciones;
    private CancionRitmo seleccion;
    private CancionRitmo cargada;
    private DificultadRitmo dificultad;
    private ZonaRitmo zona;
    private bool soloEstudio;
    private Action<bool?> alVolver;
    private EditorMapaRitmo editor;
    private PartidaRitmo partida;
    private int paginaCanciones;
    private int paginaArchivos;
    private string directorio;
    private string aviso;

    internal void Iniciar(ZonaRitmo origen, Action<bool?> retorno, CancionRitmo pistaDelRival,
        DificultadRitmo dificultadDePartida)
    {
        zona = origen;
        soloEstudio = origen == ZonaRitmo.Ambos;
        dificultad = zona == ZonaRitmo.Policia ? DificultadRitmo.Medio : DificultadRitmo.Facil;
        alVolver = retorno;

        var camaraDelEncuentro = new GameObject("Cámara del encuentro");
        camaraDelEncuentro.transform.SetParent(transform, false);
        camara = camaraDelEncuentro.AddComponent<Camera>();
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = InterfazRitmo.Fondo;
        camara.cullingMask = 0;
        camara.depth = 20f;
        camara.allowHDR = false;
        if (FindAnyObjectByType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();

        audio = gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        ui = new InterfazRitmo(transform);

        if (!soloEstudio)
        {
            AbrirPistaDelRival(pistaDelRival, dificultadDePartida);
            return;
        }

        try
        {
            canciones = BancoRitmo.Cargar();
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            canciones = new List<CancionRitmo>();
            aviso = "No se pudo abrir la carpeta de mapas del juego.";
        }

        if (canciones.Count > 0)
        {
            seleccion = canciones.Find(c => Disponible(c.Obtener(dificultad))) ?? canciones[0];
            paginaCanciones = canciones.IndexOf(seleccion) / TamanoPagina;
        }
        Biblioteca();
    }

    private void AbrirPistaDelRival(CancionRitmo pista, DificultadRitmo nivel)
    {
        if (pista?.EsLocal == true && !File.Exists(BancoRitmo.RutaAudio(pista)))
            pista = ModoDistrito.SortearPistas(BancoRitmo.CargarRepertorio(), nivel, new[] { zona })[0];

        if (pista?.ObtenerJugable(nivel, zona) == null)
        {
            ui.Pantalla("ENCUENTRO", "Mapa no disponible",
                "Este rival necesita un mapa con notas para su dificultad.", Cerrar);
            return;
        }

        Esperar("Preparando el encuentro…");
        StartCoroutine(BancoRitmo.AbrirPista(pista, (clip, error) =>
        {
            if (clip == null)
            {
                ui.Pantalla("ENCUENTRO", "Pista no disponible", error, Cerrar);
                return;
            }

            PonerAudio(clip, pista);
            pista.duracion = clip.length;
            BancoRitmo.Normalizar(pista);
            MapaRitmo mapa = pista.ObtenerJugable(nivel, zona);
            if (mapa == null)
            {
                ui.Pantalla("ENCUENTRO", "Mapa no disponible",
                    "El tramo necesita notas dentro del audio.", Cerrar);
                return;
            }

            seleccion = pista;
            IniciarPartida(mapa, false);
        }));
    }

    private bool Disponible(MapaRitmo mapa)
    {
        return mapa != null && mapa.SirvePara(zona) && mapa.CantidadJugable > 0;
    }

    private void Biblioteca()
    {
        editor = null;
        partida = null;
        audio.Stop();
        string contexto = zona == ZonaRitmo.Policia ? "Encuentro con el policía"
            : zona == ZonaRitmo.Perro ? "Encuentro con el perro" : "Canciones, tramos y notas";
        ui.Pantalla(soloEstudio ? "ESTUDIO" : "ENCUENTRO", "Biblioteca de ritmo", contexto, Cerrar);

        ui.Etiqueta("Tus canciones", 42, 173, 374, 42, 25, InterfazRitmo.Texto, FontStyle.Bold);
        ui.Boton("Importar audio", 451, 174, 179, 42, Importar, true);
        ui.Caja("Canciones", 42, 230, 588, 393, InterfazRitmo.Panel);
        if (canciones.Count == 0)
        {
            ui.Etiqueta("Importa tu primera canción", 72, 337, 520, 55, 31,
                InterfazRitmo.Texto, FontStyle.Bold);
            ui.Etiqueta("Puedes elegir un archivo MP3, WAV u OGG de tu equipo.",
                72, 400, 512, 75, 19, InterfazRitmo.Gris);
        }

        int baseLista = paginaCanciones * TamanoPagina;
        for (int i = 0; i < TamanoPagina && baseLista + i < canciones.Count; i++)
        {
            CancionRitmo item = canciones[baseLista + i];
            ui.Boton(Acortar(item.titulo, 55), 55, 244 + i * 47, 562, 40, () =>
            {
                seleccion = item;
                Biblioteca();
            }, item == seleccion);
        }
        if (canciones.Count > TamanoPagina)
        {
            ui.Boton("Anterior", 55, 576, 135, 35,
                paginaCanciones > 0 ? () => Paginar(-1) : null);
            ui.Etiqueta($"{paginaCanciones + 1} / {(canciones.Count + TamanoPagina - 1) / TamanoPagina}",
                198, 576, 276, 35, 15, InterfazRitmo.Gris,
                FontStyle.Normal, TextAnchor.MiddleCenter);
            ui.Boton("Siguiente", 482, 576, 135, 35,
                baseLista + TamanoPagina < canciones.Count ? () => Paginar(1) : null);
        }

        ui.Caja("Mapa", 656, 175, 582, 448, InterfazRitmo.Panel);
        ui.Caja("Acento", 656, 175, 582, 3, InterfazRitmo.Cian);
        ui.Etiqueta(seleccion != null ? Acortar(seleccion.titulo, 35) : "Mapa de ritmo",
            682, 199, 527, 74, 33, InterfazRitmo.Texto, FontStyle.Bold);
        ui.Etiqueta("Dificultad", 682, 288, 520, 35, 18, InterfazRitmo.Gris);
        for (int i = 0; i < 3; i++)
        {
            var nivel = (DificultadRitmo)i;
            ui.Boton(EditorMapaRitmo.Nivel(nivel), 682 + i * 177, 333, 163, 39, () =>
            {
                dificultad = nivel;
                Biblioteca();
            }, dificultad == nivel);
        }

        CancionRitmo cancion = seleccion;
        MapaRitmo mapa = cancion?.Obtener(dificultad);
        string detalle = cancion == null ? "Importa audio para crear el primer mapa."
            : mapa == null ? "Sin mapa en esta dificultad. Abre el editor para crearlo."
            : mapa.CantidadJugable == 0 ? "Ajusta el tramo en el editor para incluir las notas guardadas."
            : !mapa.SirvePara(zona) ? "Este mapa está asignado a otro encuentro."
            : $"{mapa.CantidadJugable} notas   ·   {EditorMapaRitmo.Encuentro(mapa.encuentro)}\n"
                + $"{EditorMapaRitmo.Tiempo(mapa.inicio)} — {EditorMapaRitmo.Tiempo(mapa.fin)}";
        ui.Etiqueta(detalle, 682, 394, 515, 91, 19, InterfazRitmo.Gris);
        Action editar = cancion != null ? () => CargarAudio(AbrirEditor) : null;
        Action probar = Disponible(mapa) ? () => CargarAudio(() => IniciarPartida(mapa, false)) : null;
        if (soloEstudio)
        {
            ui.Boton("Editar mapa", 682, 541, 163, 49, editar);
            ui.Boton("Probar mapa", 859, 541, 174, 49, probar, true);
            if (cancion?.EsLocal == true)
            {
                DificultadRitmo nivel = dificultad;
                bool hayMapa = mapa != null;
                Action eliminar = hayMapa ? () => PedirEliminarMapa(cancion, nivel)
                    : () => PedirEliminarCancion(cancion);
                ui.Boton(hayMapa ? "Eliminar mapa" : "Eliminar sonido", 1047, 541, 163, 49,
                    eliminar, principal: true, acento: InterfazRitmo.Rosa);
            }
        }
        else
        {
            ui.Boton("Editar mapa", 682, 541, 232, 49, editar);
            ui.Boton("Jugar", 931, 541, 279, 49, probar, true);
        }
        ui.Etiqueta(aviso ?? "Tus mapas guardados con notas entran al sorteo de la próxima partida.",
            42, 645, 1196, 35, 16, aviso == null ? InterfazRitmo.Gris : InterfazRitmo.Rosa);
    }

    private void PedirEliminarMapa(CancionRitmo cancion, DificultadRitmo nivel)
    {
        ConfirmarEliminacion(cancion, "Eliminar mapa",
            "Se quitará el mapa completo de la dificultad elegida.",
            "Dificultad · " + EditorMapaRitmo.Nivel(nivel), () => EliminarMapa(cancion, nivel));
    }

    private void PedirEliminarCancion(CancionRitmo cancion)
    {
        string detalle = cancion.mapas.Count > 0
            ? "Se borrarán el audio importado y sus mapas de todas las dificultades."
            : "Se borrará el audio importado de tu biblioteca.";
        ConfirmarEliminacion(cancion, "Eliminar sonido", detalle, null, () => EliminarCancion(cancion));
    }

    private void ConfirmarEliminacion(CancionRitmo cancion, string accion, string subtitulo,
        string detalle, Action confirmar)
    {
        ui.Pantalla("ESTUDIO", "¿" + accion + "?", subtitulo, null);
        ui.Caja("Confirmación", 320, 220, 640, 236, InterfazRitmo.Panel);
        ui.Caja("Acento", 320, 220, 640, 3, InterfazRitmo.Rosa);
        ui.Etiqueta(Acortar(cancion.titulo, 43), 348, 245, 584, 55, 29,
            InterfazRitmo.Texto, FontStyle.Bold);
        if (detalle != null)
            ui.Etiqueta(detalle, 348, 311, 584, 36, 19, InterfazRitmo.Gris);
        ui.Boton("Cancelar", 348, 377, 278, 46, Biblioteca);
        ui.Boton(accion, 646, 377, 286, 46, confirmar,
            principal: true, acento: InterfazRitmo.Rosa);
    }

    private void EliminarMapa(CancionRitmo cancion, DificultadRitmo nivel)
    {
        try
        {
            aviso = BancoRitmo.EliminarMapa(cancion, nivel)
                ? $"Mapa de dificultad {EditorMapaRitmo.Nivel(nivel)} eliminado."
                : "El mapa ya no está disponible.";
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            aviso = "No se pudo eliminar el mapa. Revisa el espacio y los permisos.";
        }
        Biblioteca();
    }

    private void EliminarCancion(CancionRitmo cancion)
    {
        int indice = canciones.IndexOf(cancion);
        try
        {
            if (indice >= 0 && BancoRitmo.EliminarCancion(cancion))
            {
                if (cargada == cancion)
                    PonerAudio(null, null);

                canciones.RemoveAt(indice);
                int siguiente = Math.Min(indice, canciones.Count - 1);
                seleccion = siguiente >= 0 ? canciones[siguiente] : null;
                paginaCanciones = Math.Max(0, siguiente) / TamanoPagina;
                aviso = "Sonido eliminado de la biblioteca.";
            }
            else
                aviso = "No se pudo eliminar este sonido de la biblioteca.";
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            aviso = "No se pudo eliminar el sonido. Revisa los permisos e inténtalo otra vez.";
        }
        Biblioteca();
    }

    private void Paginar(int direccion)
    {
        paginaCanciones += direccion;
        Biblioteca();
    }

    private static string Acortar(string texto, int maximo)
    {
        return texto.Length <= maximo ? texto : texto.Substring(0, maximo - 1) + "…";
    }

    private void Importar()
    {
#if UNITY_EDITOR
        string archivo = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Importar audio para el mapa",
            Application.persistentDataPath, new[] { "Audio", "mp3,wav,ogg" });
        if (!string.IsNullOrEmpty(archivo))
            ImportarArchivo(archivo);
#else
        if (string.IsNullOrEmpty(directorio))
        {
            directorio = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (!Directory.Exists(directorio))
                directorio = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!Directory.Exists(directorio))
                directorio = Application.persistentDataPath;
        }
        paginaArchivos = 0;
        Explorador();
#endif
    }

    private void Explorador()
    {
        ui.Pantalla("IMPORTAR", "Elige un archivo local", "MP3, WAV u OGG", Cerrar);
        InputPath(directorio);
        var entradas = new List<(string ruta, bool carpeta)>();
        try
        {
            foreach (string ruta in Directory.EnumerateDirectories(directorio))
                entradas.Add((ruta, true));
            foreach (string ruta in Directory.EnumerateFiles(directorio))
            {
                if (BancoRitmo.Tipo(Path.GetExtension(ruta)) != AudioType.UNKNOWN)
                    entradas.Add((ruta, false));
            }
            entradas.Sort((a, b) => a.carpeta == b.carpeta
                ? string.Compare(a.ruta, b.ruta, StringComparison.CurrentCultureIgnoreCase)
                : a.carpeta ? -1 : 1);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            ui.Etiqueta("No se pudo abrir esta carpeta.", 42, 562, 790, 33, 17, InterfazRitmo.Rosa);
        }

        int primero = paginaArchivos * TamanoPagina;
        for (int i = 0; i < TamanoPagina && primero + i < entradas.Count; i++)
        {
            var item = entradas[primero + i];
            ui.Boton((item.carpeta ? "[Carpeta]   " : "") + Acortar(Path.GetFileName(item.ruta), 78),
                42, 248 + i * 46, 1196, 39, () =>
                {
                    if (item.carpeta)
                        AbrirCarpeta(item.ruta);
                    else
                        ImportarArchivo(item.ruta);
                });
        }
        ui.Boton("Mis canciones", 42, 633, 164, 43, Biblioteca);
        var padre = Directory.GetParent(directorio);
        ui.Boton("Carpeta superior", 219, 633, 184, 43,
            padre != null ? () => AbrirCarpeta(padre.FullName) : null);
        ui.Boton("Anterior", 934, 633, 143, 43,
            paginaArchivos > 0 ? () => { paginaArchivos--; Explorador(); } : null);
        ui.Boton("Siguiente", 1088, 633, 150, 43,
            primero + TamanoPagina < entradas.Count ? () => { paginaArchivos++; Explorador(); } : null);
    }

    private void InputPath(string ruta)
    {
        var campo = ui.Campo(ruta, 42, 183, 1011, null);
        ui.Boton("Abrir ruta", 1069, 183, 169, 36, () => AbrirCarpeta(campo.text));
    }

    private void AbrirCarpeta(string ruta)
    {
        ruta = ruta.Trim().Trim('"');
        if (File.Exists(ruta))
            ImportarArchivo(ruta);
        else if (Directory.Exists(ruta))
        {
            directorio = Path.GetFullPath(ruta);
            paginaArchivos = 0;
            Explorador();
        }
        else
        {
            ui.Etiqueta("Esa ruta no existe en este equipo.", 42, 221, 1060, 26, 15,
                InterfazRitmo.Rosa);
        }
    }

    private void ImportarArchivo(string ruta)
    {
        Esperar("Abriendo el audio…");
        StartCoroutine(BancoRitmo.AbrirAudio(ruta, (clip, error) =>
        {
            if (clip == null)
            {
                aviso = error;
                Biblioteca();
                return;
            }

            try
            {
                seleccion = BancoRitmo.Importar(ruta, clip.length);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Destroy(clip);
                aviso = "No se pudo guardar una copia local del audio.";
                Biblioteca();
                return;
            }

            canciones.Add(seleccion);
            paginaCanciones = (canciones.Count - 1) / TamanoPagina;
            PonerAudio(clip, seleccion);
            aviso = null;
            AbrirEditor();
        }));
    }

    private void CargarAudio(Action seguir)
    {
        if (audio.clip != null && cargada == seleccion)
        {
            seguir();
            return;
        }

        CancionRitmo item = seleccion;
        Esperar("Abriendo el audio…");
        StartCoroutine(BancoRitmo.AbrirPista(item, (clip, error) =>
        {
            if (clip == null)
            {
                aviso = error;
                Biblioteca();
                return;
            }
            PonerAudio(clip, item);
            item.duracion = clip.length;
            BancoRitmo.Normalizar(item);
            aviso = null;
            seguir();
        }));
    }

    private void Esperar(string mensaje)
    {
        ui.Pantalla(soloEstudio ? "AUDIO LOCAL" : "ENCUENTRO", mensaje, "", Cerrar);
    }

    private void PonerAudio(AudioClip clip, CancionRitmo cancion)
    {
        audio.Stop();
        audio.clip = null;
        if (audioLocal != null)
            Destroy(audioLocal);
        audioLocal = cancion?.EsLocal == true ? clip : null;
        audio.clip = clip;
        cargada = cancion;
    }

    private void AbrirEditor()
    {
        editor = new EditorMapaRitmo(ui, audio, seleccion, dificultad, Biblioteca, Cerrar,
            mapa => IniciarPartida(mapa, true));
        editor.Mostrar();
    }

    private void IniciarPartida(MapaRitmo mapa, bool desdeEditor)
    {
        if (mapa.CantidadJugable == 0)
        {
            aviso = "El tramo necesita al menos una nota.";
            Biblioteca();
            return;
        }
        var videoclip = soloEstudio ? null : VideoclipRitmo.Crear(transform, camara, zona, mapa);
        partida = new PartidaRitmo(ui, audio, seleccion, mapa, desdeEditor || soloEstudio, zona, videoclip, ganado =>
        {
            partida = null;
            if (desdeEditor)
                editor.Mostrar();
            else if (soloEstudio)
                Biblioteca();
            else
                Salir(ganado);
        });
        partida.Empezar();
    }

    private void Update()
    {
        if (ui == null)
            return;

        ui.ProcesarAccion();
        if (!isActiveAndEnabled)
            return;

        int teclas = PulsoDeCarriles();
        if (partida != null)
            partida.Actualizar(teclas);
        else
            editor?.Actualizar(teclas);
    }

    private static int PulsoDeCarriles()
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        if (teclado == null)
            return 0;
        return (teclado.gKey.wasPressedThisFrame ? 1 : 0)
            | (teclado.hKey.wasPressedThisFrame ? 2 : 0)
            | (teclado.kKey.wasPressedThisFrame ? 4 : 0)
            | (teclado.lKey.wasPressedThisFrame ? 8 : 0);
#else
        return (Input.GetKeyDown(KeyCode.G) ? 1 : 0) | (Input.GetKeyDown(KeyCode.H) ? 2 : 0)
            | (Input.GetKeyDown(KeyCode.K) ? 4 : 0) | (Input.GetKeyDown(KeyCode.L) ? 8 : 0);
#endif
    }

    private void Cerrar()
    {
        Salir(null);
    }

    private void Salir(bool? resultado)
    {
        audio.Stop();
        var retorno = alVolver;
        alVolver = null;
        retorno?.Invoke(resultado);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (audio != null)
            audio.Stop();
    }

    private void OnDestroy()
    {
        if (audioLocal != null)
            Destroy(audioLocal);
    }
}
