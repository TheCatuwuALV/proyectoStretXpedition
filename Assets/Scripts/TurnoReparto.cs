using System.Collections.Generic;
using UnityEngine;

internal sealed class TurnoReparto
{
    internal enum Etapa { Recoger, ElegirRuta, Entregar, Terminado }

    internal const int TotalEntregas = 3;
    internal const string Atajo = "Atajo";
    internal const string Avenida = "Avenida";
    internal const int DanoPorBache = 20;
    private static readonly string[] nombres = { "NOCHE", "24H", "LUNA" };

    private readonly Vector3[] edificios;
    private readonly Vector3[][] rutasIniciales;
    private readonly Vector3[] atajo;
    private readonly Vector3[] avenida;
    private Vector3[] ruta;
    private int cruce;

    internal Etapa Estado { get; private set; }
    internal int Entregas { get; private set; }
    internal string RutaFinal { get; private set; }
    internal float MetrosAtajo { get; }
    internal float MetrosAvenida { get; }
    internal int Integridad { get; private set; } = 100;
    internal double TiempoTurno { get; private set; }
    internal double TiempoUrgente { get; private set; }
    internal int LimiteUrgente { get; private set; }
    internal bool UrgenteATiempo => LimiteUrgente > 0 && TiempoUrgente <= LimiteUrgente;
    internal bool LlevaFragil => Entregas == 1 && Estado == Etapa.Entregar;
    internal bool LlevaUrgente => Entregas == TotalEntregas - 1 && Estado == Etapa.Entregar;

    private int Recogida => Entregas % TotalEntregas;
    private int Destino => (Entregas + 1) % TotalEntregas;
    internal bool TieneCruce => Estado == Etapa.Entregar && cruce < ruta.Length;
    internal bool TieneObjetivo => Estado == Etapa.Recoger || Estado == Etapa.Entregar;
    internal bool PuedeUsarE => TieneObjetivo && !TieneCruce;
    internal Vector3 Objetivo => Estado == Etapa.Recoger ? edificios[Recogida]
        : TieneCruce ? ruta[cruce] : edificios[Destino];
    internal Vector3 ParadaFinal => Estado == Etapa.Recoger ? edificios[Recogida] : edificios[Destino];
    internal string NombreObjetivo => Estado == Etapa.Recoger ? nombres[Recogida]
        : TieneCruce ? NombreRuta : nombres[Destino];
    private string NombreRuta => Entregas == 0 ? "Calle sur" : Entregas == 1 ? "Calle norte" : RutaFinal;

    internal TurnoReparto(Vector3 noche, Vector3 edificio24H, Vector3 luna,
        Vector3[] calleSur, Vector3[] calleNorte, Vector3[] atajo, Vector3[] avenida)
    {
        edificios = new[] { noche, edificio24H, luna };
        rutasIniciales = new[] { calleSur, calleNorte };
        this.atajo = atajo;
        this.avenida = avenida;
        MetrosAtajo = Medir(luna, atajo, noche);
        MetrosAvenida = Medir(luna, avenida, noche);
    }

    internal void Recoger()
    {
        if (Estado != Etapa.Recoger)
            return;

        if (Entregas == TotalEntregas - 1)
        {
            Estado = Etapa.ElegirRuta;
            return;
        }

        IniciarRuta(rutasIniciales[Entregas]);
    }

    internal void Elegir(bool porAtajo, DificultadRitmo modo)
    {
        if (Estado != Etapa.ElegirRuta)
            return;

        RutaFinal = porAtajo ? Atajo : Avenida;
        LimiteUrgente = TiempoLimite(porAtajo, modo);
        IniciarRuta(porAtajo ? atajo : avenida);
    }

    internal int TiempoLimite(bool porAtajo, DificultadRitmo modo)
    {
        float margen = modo == DificultadRitmo.Facil ? 34f
            : modo == DificultadRitmo.Medio ? 26f : 18f;
        float distancia = porAtajo ? MetrosAtajo : MetrosAvenida;
        return Mathf.CeilToInt(distancia / 6f + margen);
    }

    internal void ContarTiempo(float segundos)
    {
        if (Estado == Etapa.Terminado)
            return;

        TiempoTurno += segundos;
        if (LlevaUrgente)
            TiempoUrgente += segundos;
    }

    internal int DanarPaquete()
    {
        if (!LlevaFragil)
            return 0;

        int dano = Mathf.Min(Integridad, DanoPorBache);
        Integridad -= dano;
        return dano;
    }

    internal void CopiarRecorridoPendiente(List<Vector3> puntos)
    {
        puntos.Clear();
        if (!TieneObjetivo)
            return;

        if (Estado == Etapa.Entregar)
        {
            for (int i = cruce; i < ruta.Length; i++)
                puntos.Add(ruta[i]);
        }
        puntos.Add(ParadaFinal);
    }

    internal void CopiarVistaPrevia(bool porAtajo, List<Vector3> puntos)
    {
        puntos.Clear();
        puntos.Add(edificios[Recogida]);
        puntos.AddRange(porAtajo ? atajo : avenida);
        puntos.Add(ParadaFinal);
    }

    private void IniciarRuta(Vector3[] puntos)
    {
        ruta = puntos;
        cruce = 0;
        Estado = Etapa.Entregar;
    }

    internal void PasarCruce()
    {
        if (TieneCruce)
            cruce++;
    }

    internal void Entregar()
    {
        if (Estado != Etapa.Entregar || TieneCruce)
            return;

        Entregas++;
        Estado = Entregas == TotalEntregas ? Etapa.Terminado : Etapa.Recoger;
    }

    private static float Medir(Vector3 salida, Vector3[] puntos, Vector3 destino)
    {
        float metros = 0f;
        foreach (var punto in puntos)
        {
            metros += Vector3.Distance(salida, punto);
            salida = punto;
        }
        return metros + Vector3.Distance(salida, destino);
    }
}
