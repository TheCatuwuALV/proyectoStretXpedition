using System;
using UnityEngine;
using static HudDistrito;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class EncuentroRitmico : MonoBehaviour
{
    private const float Ventana = 0.21f;
    private const float Viaje = 1.65f;
    private const float LineaDeGolpe = 540f;
    private const float InicioCarriles = 153f;
    private static readonly int[] PerroPasos = { 0, 2, 4, 6, 8, 10, 11, 12, 14, 16, 18, 20, 22, 23, 24, 28 };
    private static readonly int[] PerroCarriles = { 0, 1, 2, 3, 1, 0, 2, 3, 0, 2, 1, 3, 2, 1, 0, 3 };
    private static readonly int[] PoliciaPasos = { 0, 2, 3, 4, 6, 8, 9, 10, 12, 14, 15, 16, 18, 19, 20, 22, 23, 24, 26, 28 };
    private static readonly int[] PoliciaCarriles = { 3, 2, 0, 1, 3, 0, 2, 1, 2, 3, 0, 1, 0, 2, 3, 2, 1, 0, 3, 1 };
    private static readonly string[] Flechas = { "←", "↓", "↑", "→" };
    private static readonly Color[] Colores =
    {
        new Color32(62, 236, 218, 255), new Color32(102, 171, 255, 255),
        new Color32(198, 125, 255, 255), new Color32(255, 104, 171, 255)
    };

    private struct Nota
    {
        public float Instante;
        public int Carril;
        public bool Juzgada;
    }

    private Nota[] notas;
    private Action<bool> alSalir;
    private AudioSource musica;
    private AudioClip pista;
    private bool policia;
    private bool terminado;
    private bool ganado;
    private double inicio;
    private float fin;
    private float latido;
    private int aciertos;
    private int racha;
    private int mejorRacha;
    private int meta;
    private int ultimoCarril = -1;
    private float hastaJuicio;
    private string juicio;
    private Color colorJuicio;

    private float Ahora => (float)(AudioSettings.dspTime - inicio);
    private Color Acento => policia ? Colores[3] : Colores[0];

    internal void Iniciar(bool esPolicia, Action<bool> retorno)
    {
        policia = esPolicia;
        alSalir = retorno;
        latido = 60f / (policia ? 116f : 104f);
        int[] pasos = policia ? PoliciaPasos : PerroPasos;
        int[] carriles = policia ? PoliciaCarriles : PerroCarriles;
        notas = new Nota[pasos.Length];
        for (int i = 0; i < notas.Length; i++)
            notas[i] = new Nota { Instante = (4f + pasos[i] * 0.5f) * latido, Carril = carriles[i] };

        meta = Mathf.CeilToInt(notas.Length * 0.65f);
        fin = notas[notas.Length - 1].Instante + 0.8f;

        var camara = gameObject.AddComponent<Camera>();
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = new Color32(7, 10, 22, 255);
        camara.cullingMask = 0;
        camara.depth = 20f;
        camara.allowHDR = false;

        if (FindAnyObjectByType<AudioListener>() == null)
            gameObject.AddComponent<AudioListener>();

        musica = gameObject.AddComponent<AudioSource>();
        musica.playOnAwake = false;
        musica.spatialBlend = 0f;
        musica.volume = 0.77f;
        pista = CrearPista();
        musica.clip = pista;
        inicio = AudioSettings.dspTime + 0.16;
        musica.PlayScheduled(inicio);
    }

    private void Update()
    {
        if (notas == null)
            return;

        LeerEntrada(out int teclas, out bool confirmar, out bool escapar);
        if (terminado)
        {
            if (confirmar)
                alSalir?.Invoke(ganado);
            return;
        }

        float ahora = Ahora;
        if (escapar)
        {
            Terminar(false);
            return;
        }

        for (int i = 0; i < notas.Length; i++)
        {
            if (notas[i].Juzgada || ahora - notas[i].Instante <= Ventana)
                continue;

            notas[i].Juzgada = true;
            racha = 0;
            MostrarJuicio("Se pasó", Colores[3], notas[i].Carril, ahora);
        }

        if (ahora >= 0f)
        {
            for (int carril = 0; carril < Flechas.Length; carril++)
            {
                if ((teclas & (1 << carril)) != 0)
                    Juzgar(carril, ahora);
            }
        }

        if (ahora >= fin)
            Terminar(aciertos >= meta);
    }

    private void Juzgar(int carril, float ahora)
    {
        int indice = -1;
        float diferencia = Ventana;
        for (int i = 0; i < notas.Length; i++)
        {
            if (notas[i].Juzgada || notas[i].Carril != carril)
                continue;

            float distancia = Mathf.Abs(notas[i].Instante - ahora);
            if (distancia <= diferencia)
            {
                diferencia = distancia;
                indice = i;
            }
        }

        if (indice < 0)
        {
            racha = 0;
            MostrarJuicio("Fuera de tiempo", Colores[3], carril, ahora);
            return;
        }

        notas[indice].Juzgada = true;
        aciertos++;
        racha++;
        mejorRacha = Mathf.Max(racha, mejorRacha);
        MostrarJuicio(diferencia <= 0.09f ? "Perfecto" : "A tiempo", Colores[carril], carril, ahora);
    }

    private void MostrarJuicio(string texto, Color color, int carril, float ahora)
    {
        juicio = texto;
        colorJuicio = color;
        ultimoCarril = carril;
        hastaJuicio = ahora + 0.32f;
    }

    private void Terminar(bool exito)
    {
        ganado = exito;
        terminado = true;
        musica.Stop();
    }

    private AudioClip CrearPista()
    {
        // Pista sintetizada para que cada nota use el mismo reloj que sus controles.
        const int frecuencia = 22050;
        var datos = new float[Mathf.CeilToInt((fin + 0.18f) * frecuencia)];
        var azar = new System.Random(policia ? 41 : 29);
        float[] bajo = { 55f, 65.406f, 49f, 73.416f };
        for (int i = 0; i < datos.Length; i++)
        {
            float t = i / (float)frecuencia;
            int tiempo = (int)(t / latido);
            float parte = t - tiempo * latido;
            float kick = Mathf.Sin(2f * Mathf.PI * (47f * parte + 2.1f * (1f - Mathf.Exp(-28f * parte))))
                * Mathf.Exp(-21f * parte) * 0.31f;
            float mitad = parte % (latido * 0.5f);
            float hats = ((float)azar.NextDouble() * 2f - 1f) * Mathf.Exp(-58f * mitad) * 0.11f;
            float bajoHz = bajo[(tiempo / 2) % bajo.Length];
            float onda = Mathf.Sin(2f * Mathf.PI * bajoHz * parte)
                + 0.22f * Mathf.Sin(4f * Mathf.PI * bajoHz * parte);
            float sint = onda * 0.16f * Mathf.Clamp01(parte * 95f) * Mathf.Exp(-5.9f * parte);
            datos[i] = (kick + hats + sint) * Mathf.Clamp01((fin - t + 0.15f) * 5f);
        }

        float[] tono = { 293.665f, 349.228f, 440f, 523.251f };
        foreach (Nota nota in notas)
        {
            int muestra = Mathf.RoundToInt(nota.Instante * frecuencia);
            int largo = Mathf.Min(datos.Length - muestra, frecuencia / 6);
            for (int i = 0; i < largo; i++)
            {
                float t = i / (float)frecuencia;
                datos[muestra + i] += Mathf.Sin(2f * Mathf.PI * tono[nota.Carril] * t)
                    * 0.115f * Mathf.Clamp01(t * 180f) * Mathf.Exp(-22f * t);
            }
        }

        AudioClip clip = AudioClip.Create(policia ? "Cruce nocturno" : "Paso callejero",
            datos.Length, 1, frecuencia, false);
        clip.SetData(datos, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (pista != null)
            Destroy(pista);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || notas == null)
            return;

        Matrix4x4 antes = GUI.matrix;
        float escala = Mathf.Min(Screen.width / 960f, Screen.height / 660f);
        var margen = new Vector3((Screen.width - 960f * escala) * 0.5f,
            (Screen.height - 660f * escala) * 0.5f, 0f);
        GUI.matrix = Matrix4x4.TRS(margen, Quaternion.identity, new Vector3(escala, escala, 1f));
        Dibujar(Ahora);
        GUI.matrix = antes;
    }

    private void Dibujar(float ahora)
    {
        Caja(new Rect(110f, 39f, 740f, 582f), HudDistrito.Fondo);
        Caja(new Rect(110f, 39f, 740f, 3f), Acento);
        Escribir(new Rect(139f, 58f, 380f, 32f), policia ? "Encuentro con el policía" : "Encuentro con el perro",
            HudDistrito.Texto, 25, TextAnchor.MiddleLeft, true);
        Escribir(new Rect(500f, 62f, 322f, 24f), $"Aciertos {aciertos} / {notas.Length}",
            Acento, 16, TextAnchor.MiddleRight, true);
        Escribir(new Rect(139f, 92f, 680f, 23f), $"Pulsa la flecha al cruzar la línea · Meta {meta} aciertos",
            HudDistrito.Secundario, 15, TextAnchor.MiddleLeft);
        Caja(new Rect(139f, 126f, 683f, 2f), new Color32(55, 75, 102, 255));
        Caja(new Rect(139f, 126f, 683f * Mathf.Clamp01(ahora / fin), 2f), Acento);

        for (int c = 0; c < Flechas.Length; c++)
        {
            float x = 148f + c * 168f;
            Caja(new Rect(x, InicioCarriles, 160f, 425f), new Color32(19, 29, 55, 255));
            for (int marca = 0; marca < 5; marca++)
                Caja(new Rect(x + 8f, 207f + marca * 62f, 144f, 1f), new Color32(33, 51, 80, 255));
            Color receptor = new Color32(45, 60, 86, 255);
            if (ultimoCarril == c && ahora < hastaJuicio)
                receptor = colorJuicio;
            Caja(new Rect(x + 11f, LineaDeGolpe - 14f, 138f, 29f), receptor);
            Caja(new Rect(x + 11f, LineaDeGolpe - 1f, 138f, 2f), Colores[c]);
            Escribir(new Rect(x, 583f, 160f, 27f), Flechas[c], Colores[c], 24, TextAnchor.MiddleCenter, true);
        }

        foreach (Nota nota in notas)
        {
            if (nota.Juzgada)
                continue;
            float y = LineaDeGolpe + (ahora - nota.Instante) * (LineaDeGolpe - InicioCarriles) / Viaje;
            if (y < InicioCarriles + 10f || y > 571f)
                continue;

            float x = 146f + 168f * nota.Carril;
            Color color = Colores[nota.Carril];
            Caja(new Rect(x + 36f, y - 8f, 92f, 16f), color);
            Caja(new Rect(x + 46f, y - 3f, 72f, 2f), new Color32(249, 253, 255, 225));
        }

        if (!terminado && ahora < latido * 3f)
        {
            int faltan = Mathf.Max(1, Mathf.CeilToInt(3f - Mathf.Max(0f, ahora) / latido));
            var cuenta = new Rect(410f, 272f, 140f, 69f);
            Caja(cuenta, HudDistrito.Fondo);
            Escribir(cuenta, faltan.ToString(), Acento, 42, TextAnchor.MiddleCenter, true);
        }
        else if (!terminado && ahora < hastaJuicio)
        {
            Escribir(new Rect(306f, 145f, 348f, 39f), juicio, colorJuicio, 20,
                TextAnchor.MiddleCenter, true);
        }

        if (terminado)
            DibujarResultado();
    }

    private void DibujarResultado()
    {
        Caja(new Rect(110f, 135f, 740f, 486f), new Color32(7, 12, 24, 212));
        Caja(new Rect(258f, 257f, 444f, 189f), new Color32(14, 23, 42, 255));
        Caja(new Rect(258f, 257f, 444f, 3f), ganado ? Colores[0] : Colores[3]);
        Escribir(new Rect(278f, 275f, 404f, 35f), ganado ? "Encuentro superado" : "Encuentro perdido",
            ganado ? Colores[0] : Colores[3], 24, TextAnchor.MiddleCenter, true);
        Escribir(new Rect(278f, 319f, 404f, 23f), $"{aciertos} aciertos   ·   Racha {mejorRacha}",
            HudDistrito.Texto, 16, TextAnchor.MiddleCenter);
        if (!ganado)
            Escribir(new Rect(278f, 347f, 404f, 19f), "−20% de batería", HudDistrito.Secundario, 14,
                TextAnchor.MiddleCenter);
        Caja(new Rect(332f, 385f, 296f, 39f), new Color32(36, 56, 82, 255));
        Escribir(new Rect(332f, 385f, 296f, 39f), "Enter · Volver al barrio",
            HudDistrito.Texto, 16, TextAnchor.MiddleCenter, true);
    }

    private static void LeerEntrada(out int flechas, out bool confirmar, out bool escapar)
    {
#if ENABLE_INPUT_SYSTEM
        var teclado = Keyboard.current;
        if (teclado == null)
        {
            flechas = 0;
            confirmar = false;
            escapar = false;
            return;
        }

        flechas = (teclado.leftArrowKey.wasPressedThisFrame ? 1 : 0)
            | (teclado.downArrowKey.wasPressedThisFrame ? 2 : 0)
            | (teclado.upArrowKey.wasPressedThisFrame ? 4 : 0)
            | (teclado.rightArrowKey.wasPressedThisFrame ? 8 : 0);
        confirmar = teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame;
        escapar = teclado.escapeKey.wasPressedThisFrame;
#else
        flechas = (Input.GetKeyDown(KeyCode.LeftArrow) ? 1 : 0)
            | (Input.GetKeyDown(KeyCode.DownArrow) ? 2 : 0)
            | (Input.GetKeyDown(KeyCode.UpArrow) ? 4 : 0)
            | (Input.GetKeyDown(KeyCode.RightArrow) ? 8 : 0);
        confirmar = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        escapar = Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}
