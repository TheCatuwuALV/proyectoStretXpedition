#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;

internal static class ArchivosDelEstudioWeb
{
    private static readonly Vector3[] Esquinas = new Vector3[4];
    private static readonly ConditionalWeakTable<AudioClip, float[]> Ondas =
        new ConditionalWeakTable<AudioClip, float[]>();

    internal static void ActualizarZonas(RectTransform panel, RectTransform archivos, RectTransform carpeta)
    {
        EnviarZona(0, panel);
        EnviarZona(1, archivos);
        EnviarZona(2, carpeta);
    }

    private static void EnviarZona(int zona, RectTransform rect)
    {
        rect.GetWorldCorners(Esquinas);
        Vector2 inferior = RectTransformUtility.WorldToScreenPoint(null, Esquinas[0]);
        Vector2 superior = RectTransformUtility.WorldToScreenPoint(null, Esquinas[2]);
        StreetWebZona(zona, inferior.x / Screen.width, 1f - superior.y / Screen.height,
            superior.x / Screen.width, 1f - inferior.y / Screen.height);
    }

    internal static void ElegirArchivos() => StreetWebElegir(0);
    internal static void ElegirCarpeta() => StreetWebElegir(1);
    internal static void Desactivar() => StreetWebCerrarSelector();
    internal static void Sincronizar() => JS_FileSystem_Sync();

    internal static (string ruta, string aviso) TomarImportacion()
    {
        string resultado = StreetWebTomar();
        if (string.IsNullOrEmpty(resultado))
            return (null, null);
        return resultado.StartsWith("/", StringComparison.Ordinal) ? (resultado, null) : (null, resultado);
    }

    internal static void LiberarImportacion(string ruta)
    {
        if (!string.IsNullOrEmpty(ruta))
            StreetWebLiberarImportacion(ruta);
    }

    internal static bool ObtenerOnda(AudioClip clip, out float[] onda) => Ondas.TryGetValue(clip, out onda);

    internal static IEnumerator AbrirAudio(string ruta, Action<AudioClip, string> despues)
    {
        int carga = StreetWebDecodificar(ruta);
        AudioClip clip = null;
        string aviso = null;
        try
        {
            int muestras, canales, frecuencia;
            while ((muestras = StreetWebDatosAudio(carga, out canales, out frecuencia)) == 0)
                yield return null;

            if (muestras < 0)
            {
                aviso = muestras == -2 ? "La pista es demasiado grande para el navegador. Importa un tramo más corto."
                    : muestras == -3 ? "No se encontró el audio guardado en este navegador."
                    : "El navegador no pudo leer el audio. Prueba con MP3 o WAV PCM.";
            }
            else
            {
                int cantidadPicos = Mathf.Clamp(muestras / 512, 24, 1300);
                var picos = new float[cantidadPicos];
                var datos = new float[muestras * canales];
                if (StreetWebCopiarAudio(carga, datos, picos, cantidadPicos) != 0)
                {
                    clip = AudioClip.Create(Path.GetFileNameWithoutExtension(ruta),
                        muestras, canales, frecuencia, false);
                    if (clip != null && clip.SetData(datos, 0))
                        Ondas.Add(clip, picos);
                    else
                    {
                        if (clip != null)
                            UnityEngine.Object.Destroy(clip);
                        clip = null;
                    }
                }
                if (clip == null)
                    aviso = "No se pudo preparar el audio. Prueba con una pista más corta.";
            }
        }
        finally
        {
            StreetWebLiberarAudio(carga);
        }
        despues(clip, aviso);
    }

    [DllImport("__Internal")]
    private static extern void StreetWebZona(int zona, float izquierda, float arriba, float derecha, float abajo);

    [DllImport("__Internal")]
    private static extern void StreetWebElegir(int carpeta);

    [DllImport("__Internal")]
    private static extern string StreetWebTomar();

    [DllImport("__Internal")]
    private static extern void StreetWebCerrarSelector();

    [DllImport("__Internal")]
    private static extern void StreetWebLiberarImportacion(string ruta);

    [DllImport("__Internal")]
    private static extern void JS_FileSystem_Sync();

    [DllImport("__Internal")]
    private static extern int StreetWebDecodificar(string ruta);

    [DllImport("__Internal")]
    private static extern int StreetWebDatosAudio(int carga, out int canales, out int frecuencia);

    [DllImport("__Internal")]
    private static extern int StreetWebCopiarAudio(int carga, [Out] float[] datos, [Out] float[] picos, int cantidadPicos);

    [DllImport("__Internal")]
    private static extern void StreetWebLiberarAudio(int carga);
}
#endif
