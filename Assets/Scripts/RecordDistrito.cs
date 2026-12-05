using System;
using System.Globalization;
using UnityEngine;

internal readonly struct MarcaTurno
{
    internal readonly int Centisegundos;
    internal readonly int Integridad;
    internal bool Existe => Centisegundos > 0;

    internal MarcaTurno(int centisegundos, int integridad)
    {
        Centisegundos = centisegundos;
        Integridad = integridad;
    }

    internal static string Formato(int centisegundos)
    {
        return $"{centisegundos / 6000:00}:{centisegundos / 100 % 60:00}.{centisegundos % 100:00}";
    }

    internal static int Medir(double segundos)
    {
        return Math.Max(1, (int)Math.Min(int.MaxValue, Math.Round(segundos * 100.0)));
    }
}

internal static class RecordDistrito
{
    internal static MarcaTurno Registrar(DificultadRitmo modo, TurnoReparto turno,
        out bool nuevaMarca, out bool errorGuardado)
    {
        nuevaMarca = false;
        errorGuardado = false;
        string clave = "StreetXpedition.RecordTurno.v1." + modo + "." + turno.RutaFinal;
        MarcaTurno anterior = Leer(clave);
        if (turno.Estado != TurnoReparto.Etapa.Terminado || !turno.UrgenteATiempo)
            return anterior;

        int tiempo = MarcaTurno.Medir(turno.TiempoTurno);
        if (anterior.Existe && (tiempo > anterior.Centisegundos
            || (tiempo == anterior.Centisegundos && turno.Integridad <= anterior.Integridad)))
            return anterior;

        try
        {
            string valor = tiempo.ToString(CultureInfo.InvariantCulture) + "|"
                + turno.Integridad.ToString(CultureInfo.InvariantCulture);
            PlayerPrefs.SetString(clave, valor);
            PlayerPrefs.Save();
        }
        catch (PlayerPrefsException)
        {
            errorGuardado = true;
            return anterior;
        }

        nuevaMarca = true;
        return new MarcaTurno(tiempo, turno.Integridad);
    }

    private static MarcaTurno Leer(string clave)
    {
        string[] datos = PlayerPrefs.GetString(clave, "").Split('|');
        if (datos.Length == 2
            && int.TryParse(datos[0], NumberStyles.None, CultureInfo.InvariantCulture, out int tiempo)
            && int.TryParse(datos[1], NumberStyles.None, CultureInfo.InvariantCulture, out int integridad)
            && tiempo > 0 && integridad >= 0 && integridad <= 100)
            return new MarcaTurno(tiempo, integridad);

        return default;
    }
}
