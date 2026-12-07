using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class PartidaRitmo
{
    internal const float CuentaAtras = 1.95f;
    private readonly InterfazRitmo ui;
    private readonly AudioSource audio;
    private readonly VideoclipRitmo videoclip;
    private readonly List<NotaRitmo> notas;
    private readonly bool[] resueltas;
    private readonly Action<bool> salida;
    private readonly string titulo;
    private readonly float ventana;
    private readonly int meta;
    private readonly float inicioTramo;
    private readonly float duracionTramo;
    private readonly bool practica;
    private readonly int penalizacion;
    private readonly string subtitulo;
    private double inicioAudio;
    private int aciertos;
    private int racha;
    private int mejorRacha;
    private int ultimoCarril = -1;
    private float ultimoPulso = -10f;
    private string ultimoJuicio;
    private Color colorJuicio;
    private CarrilesRitmo carriles;
    private Text cuenta;
    private Text marcador;
    private Text juicio;
    private Text duracion;
    private RectTransform progreso;

    public PartidaRitmo(InterfazRitmo ui, AudioSource audio, CancionRitmo cancion, MapaRitmo mapa,
        bool practica, ZonaRitmo zona, VideoclipRitmo videoclip, Action<bool> salida)
    {
        this.ui = ui;
        this.audio = audio;
        this.videoclip = videoclip;
        this.practica = practica;
        this.salida = salida;
        penalizacion = ModoDistrito.Danos(mapa.dificultad).encuentro;
        titulo = cancion.titulo;
        string rival = practica ? "" : EditorMapaRitmo.Encuentro(zona) + "    ·    ";
        string dificultad = practica ? EditorMapaRitmo.Nivel(mapa.dificultad)
            : ModoDistrito.Nombre(mapa.dificultad);
        subtitulo = rival + dificultad + "    ·    "
            + EditorMapaRitmo.Tiempo(mapa.inicio) + " — " + EditorMapaRitmo.Tiempo(mapa.fin);
        inicioTramo = mapa.inicio;
        duracionTramo = mapa.fin - mapa.inicio;
        notas = mapa.notas.FindAll(n => mapa.Contiene(n.segundo));
        resueltas = new bool[notas.Count];
        ventana = mapa.dificultad == DificultadRitmo.Facil ? 0.22f
            : mapa.dificultad == DificultadRitmo.Medio ? 0.16f : 0.12f;
        float minimo = mapa.dificultad == DificultadRitmo.Facil ? 0.6f
            : mapa.dificultad == DificultadRitmo.Medio ? 0.7f : 0.8f;
        meta = Mathf.CeilToInt(notas.Count * minimo);
    }

    public bool Terminada { get; private set; }

    public void Empezar()
    {
        ui.Pantalla(practica ? "PRUEBA" : "ENCUENTRO", titulo, subtitulo, null, videoclip != null);
        ui.Boton("Abandonar", 1062, 26, 176, 40, () => Finalizar(false));
        ui.Caja("Marcador", 42, 174, 230, 389, InterfazRitmo.Panel);
        ui.Caja("Acento", 42, 174, 3, 389, InterfazRitmo.Cian);
        ui.Etiqueta("Meta del mapa", 63, 200, 193, 28, 17, InterfazRitmo.Gris);
        ui.Etiqueta($"{meta} aciertos", 63, 233, 193, 51, 33, InterfazRitmo.Texto, FontStyle.Bold);
        ui.Etiqueta("Pulsa la tecla cuando la nota cruce la línea.", 63, 296, 188, 103, 18,
            InterfazRitmo.Gris);
        ui.Etiqueta("G    H    K    L", 63, 422, 193, 37, 23, InterfazRitmo.Cian, FontStyle.Bold);

        ui.Caja("Estadísticas", 1008, 174, 230, 389, InterfazRitmo.Panel);
        ui.Caja("Acento", 1235, 174, 3, 389, InterfazRitmo.Rosa);
        ui.Etiqueta("Aciertos", 1030, 200, 181, 28, 17, InterfazRitmo.Gris);
        marcador = ui.Etiqueta("", 1030, 232, 185, 89, 29, InterfazRitmo.Texto, FontStyle.Bold);
        juicio = ui.Etiqueta("", 1030, 365, 187, 58, 21, InterfazRitmo.Cian, FontStyle.Bold);

        carriles = new CarrilesRitmo(ui, notas, resueltas, videoclip != null);
        for (int i = 0; i < 4; i++)
        {
            float centro = CarrilesRitmo.CentroDeReceptor(i);
            ui.Etiqueta(InterfazRitmo.Teclas[i], centro - 64, 574, 128, 36, 25,
                InterfazRitmo.Carriles[i], FontStyle.Bold, TextAnchor.MiddleCenter);
        }
        cuenta = ui.Etiqueta("", 486, 210, 308, 138, 68, InterfazRitmo.Lima,
            FontStyle.Bold, TextAnchor.MiddleCenter);

        ui.Caja("Duración", 290, 636, 700, 7, InterfazRitmo.Borde);
        progreso = ui.Caja("Progreso", 290, 636, 1, 7, InterfazRitmo.Cian).rectTransform;
        duracion = ui.Etiqueta("", 290, 651, 700, 29, 15, InterfazRitmo.Gris,
            FontStyle.Normal, TextAnchor.MiddleRight);

        audio.Stop();
        int muestra = Mathf.Clamp(Mathf.RoundToInt(inicioTramo * audio.clip.frequency),
            0, audio.clip.samples - 1);
        audio.timeSamples = muestra;
        inicioAudio = AudioSettings.dspTime + CuentaAtras;
        audio.PlayScheduled(inicioAudio);
        audio.SetScheduledEndTime(inicioAudio + duracionTramo);
        Actualizar(0);
    }

    public void Actualizar(int pulsos)
    {
        if (Terminada)
            return;

        float ahora = (float)(AudioSettings.dspTime - inicioAudio);
        float reloj = ahora + inicioTramo;
        for (int i = 0; i < notas.Count; i++)
        {
            if (!resueltas[i] && reloj - notas[i].segundo > ventana)
            {
                resueltas[i] = true;
                racha = 0;
                Juzgar("Se pasó", InterfazRitmo.Rosa, notas[i].carril, ahora);
            }
        }

        if (ahora >= -ventana && ahora < duracionTramo + ventana)
        {
            for (int carril = 0; carril < 4; carril++)
            {
                if ((pulsos & (1 << carril)) != 0)
                    Golpe(carril, reloj, ahora);
            }
        }

        if (ahora > duracionTramo + ventana)
        {
            Finalizar(aciertos >= meta);
            return;
        }

        videoclip?.Actualizar(ahora);
        marcador.text = $"{aciertos} / {notas.Count}\nRacha {racha}";
        float flash = Mathf.Clamp01(1f - (ahora - ultimoPulso) * 3.7f);
        juicio.text = flash > 0f ? ultimoJuicio : "";
        juicio.color = colorJuicio;
        cuenta.text = ahora < -0.17f ? Mathf.CeilToInt(-ahora * 1.35f).ToString() : "";
        carriles.Posicion(reloj, ultimoCarril, flash);
        progreso.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            700f * Mathf.Clamp01(ahora / duracionTramo));
        duracion.text = EditorMapaRitmo.Tiempo(Mathf.Min(ahora, duracionTramo)) + " / "
            + EditorMapaRitmo.Tiempo(duracionTramo);
    }

    private void Golpe(int carril, float reloj, float ahora)
    {
        int mejor = -1;
        float tiempo = ventana;
        for (int i = 0; i < notas.Count; i++)
        {
            if (resueltas[i] || notas[i].carril != carril)
                continue;

            float error = Mathf.Abs(reloj - notas[i].segundo);
            if (error <= tiempo)
            {
                mejor = i;
                tiempo = error;
            }
        }

        if (mejor < 0)
        {
            racha = 0;
            Juzgar("Fuera de tiempo", InterfazRitmo.Rosa, carril, ahora);
            return;
        }

        resueltas[mejor] = true;
        aciertos++;
        racha++;
        mejorRacha = Mathf.Max(mejorRacha, racha);
        Juzgar(tiempo <= ventana * 0.45f ? "Perfecto" : "A tiempo",
            InterfazRitmo.Carriles[carril], carril, ahora);
    }

    private void Juzgar(string texto, Color color, int carril, float ahora)
    {
        ultimoJuicio = texto;
        colorJuicio = color;
        ultimoCarril = carril;
        ultimoPulso = ahora;
    }

    private void Finalizar(bool ganado)
    {
        if (Terminada)
            return;
        Terminada = true;
        audio.Stop();
        Color acento = ganado ? InterfazRitmo.Lima : InterfazRitmo.Rosa;
        ui.Pantalla("RESULTADO", ganado ? "Mapa superado" : "Intenta de nuevo", titulo, null, videoclip != null);
        ui.Caja("Tarjeta", 252, 209, 776, 322, InterfazRitmo.Panel);
        ui.Caja("Línea", 252, 209, 776, 3, acento);
        ui.Etiqueta($"{aciertos} / {notas.Count}", 292, 234, 696, 114, 76, acento, FontStyle.Bold,
            TextAnchor.MiddleCenter);
        ui.Etiqueta($"Aciertos     ·     Racha máxima {mejorRacha}", 292, 355, 696, 42, 23,
            InterfazRitmo.Texto, FontStyle.Normal, TextAnchor.MiddleCenter);
        if (!practica && !ganado)
            ui.Etiqueta($"Pérdida de hasta {penalizacion} puntos de batería", 292, 411, 696, 35, 17, InterfazRitmo.Gris,
                FontStyle.Normal, TextAnchor.MiddleCenter);
        ui.Boton(practica ? "Volver al editor" : "Volver al barrio", 484, 555, 312, 51,
            () => salida(ganado), true);
    }
}
