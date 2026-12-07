using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

internal enum DificultadRitmo { Facil, Medio, Dificil }
internal enum ZonaRitmo { Ambos, Perro, Policia }

[Serializable]
internal sealed class NotaRitmo
{
    public float segundo;
    public int carril;
}

[Serializable]
internal sealed class MapaRitmo
{
    public DificultadRitmo dificultad;
    public ZonaRitmo encuentro;
    public float inicio;
    public float fin;
    public List<NotaRitmo> notas = new List<NotaRitmo>();

    public bool Contiene(float tiempo)
    {
        return tiempo >= inicio && tiempo < fin;
    }

    public bool SirvePara(ZonaRitmo zona)
    {
        return zona == ZonaRitmo.Ambos || encuentro == ZonaRitmo.Ambos || zona == encuentro;
    }

    public int CantidadJugable
    {
        get
        {
            int total = 0;
            foreach (var nota in notas)
            {
                if (Contiene(nota.segundo))
                    total++;
            }
            return total;
        }
    }

    public void Ordenar()
    {
        notas.Sort((a, b) => a.segundo.CompareTo(b.segundo));
    }
}

[Serializable]
internal sealed class CancionRitmo
{
    public string id;
    public string titulo;
    public string extension;
    public float duracion;
    public List<MapaRitmo> mapas = new List<MapaRitmo>();

    public bool EsLocal => Guid.TryParseExact(id, "N", out _);

    public MapaRitmo Obtener(DificultadRitmo dificultad)
    {
        return mapas.Find(m => m.dificultad == dificultad);
    }

    public MapaRitmo ObtenerJugable(DificultadRitmo dificultad, ZonaRitmo zona)
    {
        MapaRitmo mapa = Obtener(dificultad);
        return mapa != null && mapa.SirvePara(zona) && mapa.CantidadJugable > 0 ? mapa : null;
    }

    public MapaRitmo Preparar(DificultadRitmo dificultad)
    {
        var mapa = Obtener(dificultad);
        if (mapa != null)
            return mapa;

        mapa = new MapaRitmo { dificultad = dificultad, inicio = 0f, fin = duracion };
        mapas.Add(mapa);
        return mapa;
    }
}

internal static class BancoRitmo
{
    private const string RutaPistas = "RitmoBase/";

    [Serializable]
    private sealed class Repertorio
    {
        public List<CancionRitmo> pistas;
    }

    public static string Carpeta => Path.Combine(Application.persistentDataPath, "MapasRitmo");

    public static List<CancionRitmo> CargarRepertorio()
    {
        TextAsset archivo = Resources.Load<TextAsset>(RutaPistas + "Catalogo");
        var repertorio = archivo != null ? JsonUtility.FromJson<Repertorio>(archivo.text) : null;
        var pistas = repertorio?.pistas ?? new List<CancionRitmo>();
        pistas.RemoveAll(pista => pista == null || string.IsNullOrEmpty(pista.id));
        foreach (var pista in pistas)
            Normalizar(pista);

        try
        {
            pistas.AddRange(Cargar());
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning("No se pudo abrir la carpeta de música local.");
        }
        return pistas;
    }

    public static AudioType Tipo(string extension)
    {
        switch (extension.ToLowerInvariant())
        {
            case ".mp3": return AudioType.MPEG;
            case ".wav": return AudioType.WAV;
            case ".ogg": return AudioType.OGGVORBIS;
            default: return AudioType.UNKNOWN;
        }
    }

    public static List<CancionRitmo> Cargar()
    {
        var canciones = new List<CancionRitmo>();
        if (!Directory.Exists(Carpeta))
            return canciones;

        foreach (string directorio in Directory.EnumerateDirectories(Carpeta))
        {
            string id = Path.GetFileName(directorio);
            if (!Guid.TryParseExact(id, "N", out _))
                continue;

            try
            {
                string archivo = Path.Combine(directorio, "mapas.json");
                if (!File.Exists(archivo))
                    continue;
                CancionRitmo cancion = JsonUtility.FromJson<CancionRitmo>(File.ReadAllText(archivo));
                if (cancion == null || cancion.id != id || string.IsNullOrEmpty(cancion.extension)
                    || Tipo(cancion.extension) == AudioType.UNKNOWN || !File.Exists(RutaAudio(cancion)))
                    continue;
                Normalizar(cancion);
                canciones.Add(cancion);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning("No se pudo leer un mapa local de ritmo.");
            }
        }

        canciones.Sort((a, b) => string.Compare(a.titulo, b.titulo, StringComparison.CurrentCultureIgnoreCase));
        return canciones;
    }

    public static string RutaAudio(CancionRitmo cancion)
    {
        return Path.Combine(Carpeta, cancion.id, "audio" + cancion.extension);
    }

    public static CancionRitmo Importar(string ruta, float duracion)
    {
        string extension = Path.GetExtension(ruta).ToLowerInvariant();
        if (Tipo(extension) == AudioType.UNKNOWN)
            throw new ArgumentException("Elige un archivo MP3, WAV u OGG.");

        var cancion = new CancionRitmo
        {
            id = Guid.NewGuid().ToString("N"),
            titulo = Path.GetFileNameWithoutExtension(ruta),
            extension = extension,
            duracion = duracion
        };
        Directory.CreateDirectory(Path.Combine(Carpeta, cancion.id));
        File.Copy(ruta, RutaAudio(cancion));
        Guardar(cancion);
        return cancion;
    }

    public static void Normalizar(CancionRitmo cancion)
    {
        if (!EsTiempoValido(cancion.duracion) || cancion.duracion <= 0f)
            cancion.duracion = 1f;
        if (cancion.mapas == null)
            cancion.mapas = new List<MapaRitmo>();
        cancion.mapas.RemoveAll(m => m == null || (int)m.dificultad < 0 || (int)m.dificultad > 2);
        if (string.IsNullOrWhiteSpace(cancion.titulo))
            cancion.titulo = "Pista local";

        foreach (var mapa in cancion.mapas)
        {
            float minimo = Mathf.Min(0.1f, cancion.duracion);
            mapa.inicio = Mathf.Clamp(EsTiempoValido(mapa.inicio) ? mapa.inicio : 0f, 0f,
                cancion.duracion - minimo);
            mapa.fin = Mathf.Clamp(EsTiempoValido(mapa.fin) ? mapa.fin : cancion.duracion,
                mapa.inicio + minimo, cancion.duracion);
            if ((int)mapa.encuentro < 0 || (int)mapa.encuentro > 2)
                mapa.encuentro = ZonaRitmo.Ambos;
            if (mapa.notas == null)
                mapa.notas = new List<NotaRitmo>();
            mapa.notas.RemoveAll(n => n == null || n.carril < 0 || n.carril > 3
                || !EsTiempoValido(n.segundo) || n.segundo < 0f);
            mapa.Ordenar();
        }
    }

    private static bool EsTiempoValido(float valor)
    {
        return !float.IsNaN(valor) && !float.IsInfinity(valor);
    }

    public static void Guardar(CancionRitmo cancion)
    {
        string carpeta = Path.Combine(Carpeta, cancion.id);
        string destino = Path.Combine(carpeta, "mapas.json");
        string borrador = Path.Combine(carpeta, "mapas.tmp");
        File.WriteAllText(borrador, JsonUtility.ToJson(cancion, true));

        if (File.Exists(destino))
            File.Replace(borrador, destino, null);
        else
            File.Move(borrador, destino);
    }

    public static bool EliminarMapa(CancionRitmo cancion, DificultadRitmo dificultad)
    {
        if (!cancion.EsLocal || cancion.Obtener(dificultad) == null)
            return false;

        List<MapaRitmo> anteriores = cancion.mapas;
        cancion.mapas = anteriores.FindAll(mapa => mapa.dificultad != dificultad);
        try
        {
            Guardar(cancion);
        }
        catch
        {
            cancion.mapas = anteriores;
            throw;
        }

        return true;
    }

    public static bool EliminarCancion(CancionRitmo cancion)
    {
        if (cancion?.EsLocal != true || string.IsNullOrEmpty(cancion.extension)
            || Tipo(cancion.extension) == AudioType.UNKNOWN)
            return false;

        string carpeta = Path.Combine(Carpeta, cancion.id);
        string retirada = Path.Combine(Carpeta, "eliminada-" + Guid.NewGuid().ToString("N"));
        try
        {
            if ((File.GetAttributes(carpeta) & FileAttributes.ReparsePoint) != 0)
                return false;

            // Retira toda la entrada a la vez. Cargar solo reconoce carpetas con un GUID.
            Directory.Move(carpeta, retirada);
        }
        catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
        {
            return true;
        }

        try
        {
            File.Delete(Path.Combine(retirada, "audio" + cancion.extension));
            File.Delete(Path.Combine(retirada, "mapas.json"));
            File.Delete(Path.Combine(retirada, "mapas.tmp"));
            Directory.Delete(retirada);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogWarning("La canción se retiró de la biblioteca y quedaron archivos pendientes de limpiar.");
        }

        return true;
    }

    public static IEnumerator AbrirPista(CancionRitmo cancion, Action<AudioClip, string> despues,
        bool fondo = false)
    {
        if (cancion.EsLocal)
        {
            yield return AbrirAudio(RutaAudio(cancion), despues, fondo);
            yield break;
        }

        AudioClip clip = null;
        if (fondo)
        {
            var completa = Resources.LoadAsync<AudioClip>(RutaPistas + "Fondo/" + cancion.id);
            yield return completa;
            clip = completa.asset as AudioClip;
        }
        if (clip == null)
        {
            var tramo = Resources.LoadAsync<AudioClip>(RutaPistas + cancion.id);
            yield return tramo;
            clip = tramo.asset as AudioClip;
        }

        despues(clip, clip == null ? "No se encontró el audio de esta pista." : null);
    }

    public static IEnumerator AbrirAudio(string ruta, Action<AudioClip, string> despues,
        bool conservarComprimido = false)
    {
        AudioType tipo = Tipo(Path.GetExtension(ruta));
        if (tipo == AudioType.UNKNOWN || !File.Exists(ruta))
        {
            despues(null, "Elige un archivo local MP3, WAV u OGG.");
            yield break;
        }

        // La URI siempre se construye a partir de un archivo que existe en disco.
        Uri uri = new Uri(Path.GetFullPath(ruta));
        if (!uri.IsFile)
        {
            despues(null, "Elige un archivo de este equipo.");
            yield break;
        }

        using (var solicitud = UnityWebRequestMultimedia.GetAudioClip(uri, tipo))
        {
            var datos = (DownloadHandlerAudioClip)solicitud.downloadHandler;
            datos.streamAudio = false;
            datos.compressed = conservarComprimido;
            yield return solicitud.SendWebRequest();
            AudioClip clip = solicitud.result == UnityWebRequest.Result.Success ? datos.audioClip : null;
            if (clip == null || clip.samples == 0 || clip.loadState == AudioDataLoadState.Failed)
            {
                if (clip != null)
                    UnityEngine.Object.Destroy(clip);
                despues(null, "Unity no pudo leer ese audio. Prueba un WAV PCM, OGG o MP3.");
            }
            else
            {
                despues(clip, null);
            }
        }
    }
}
