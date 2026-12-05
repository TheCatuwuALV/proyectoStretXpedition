using System.Collections.Generic;
using UnityEngine;

internal sealed class MinimapaDistrito
{
    private const int Resolucion = 384;
    private const int ResolucionLocal = 112;
    private const float AlcanceLocal = 52f;
    private const float DiametroMaximo = 104f;
    private static readonly Vector2 CentroLocal = Vector2.one * ((ResolucionLocal - 1) * 0.5f);
    private static readonly Color32 Asfalto = new Color32(43, 63, 82, 255);
    private static readonly Color32 Manzana = new Color32(19, 31, 47, 255);
    private static readonly Color32 Edificio = new Color32(62, 81, 107, 255);
    private static readonly Color32 Borde = new Color32(89, 149, 176, 255);
    private static readonly Color32 FueraDelBarrio = new Color32(10, 19, 31, 255);
    private static readonly Color Cian = new Color32(90, 245, 225, 255);
    private static readonly Color Rosa = new Color32(255, 112, 181, 255);
    private static readonly Color Ambar = new Color32(255, 197, 100, 255);
    private static readonly Color Celeste = new Color32(145, 193, 255, 255);
    private static readonly Color Jugador = new Color32(255, 242, 175, 255);

    private readonly RedCalles calles;
    private readonly Texture2D plano;
    private readonly Texture2D planoCircular;
    private readonly Color32[] planoPixeles = new Color32[Resolucion * Resolucion];
    private readonly Color32[] pixelesLocales = new Color32[ResolucionLocal * ResolucionLocal];
    private readonly bool[] interior = new bool[ResolucionLocal * ResolucionLocal];
    private readonly int[] columnas = new int[ResolucionLocal];
    private readonly Rect limites;
    private readonly List<Vector3> ruta = new List<Vector3>();
    private readonly List<Vector3> pendientes = new List<Vector3>();
    private readonly List<Vector3> vistaAtajo = new List<Vector3>();
    private readonly List<Vector3> vistaAvenida = new List<Vector3>();
    private readonly Vector3[] paradas;
    private Vector3 desdeUltimoCalculo;
    private Vector3 objetivoDeRuta;
    private float volverACalcular;
    private bool tieneRutaCalculada;
    private bool vistaPrevia;

    internal bool Ampliado { get; set; }

    internal MinimapaDistrito(RedCalles calles, Collider[] suelo, List<Transform> piezas,
        Vector3 noche, Vector3 tienda, Vector3 luna)
    {
        this.calles = calles;
        paradas = new[] { noche, tienda, luna };
        limites = LimitesDelBarrio(suelo);

        System.Array.Fill(planoPixeles, Manzana);
        foreach (var tramo in calles.Tramos)
        {
            Vector3 min = Vector3.Min(tramo.desde, tramo.hasta);
            Vector3 max = Vector3.Max(tramo.desde, tramo.hasta);
            PintarRectangulo(planoPixeles, min.x - 3.3f, min.z - 3.3f,
                max.x + 3.3f, max.z + 3.3f, Asfalto);
        }

        foreach (var pieza in piezas)
        {
            string nombre = pieza.name;
            if (!nombre.StartsWith("01_Pequeno_Noche", System.StringComparison.Ordinal)
                && !nombre.StartsWith("02_Mediano_24H", System.StringComparison.Ordinal)
                && !nombre.StartsWith("03_Grande_Luna", System.StringComparison.Ordinal))
                continue;
            if (pieza.TryGetComponent(out BoxCollider collider))
            {
                Bounds volumen = collider.bounds;
                PintarRectangulo(planoPixeles, volumen.min.x, volumen.min.z,
                    volumen.max.x, volumen.max.z, Edificio);
            }
        }

        plano = CrearTextura(Resolucion, "Plano del barrio");
        plano.SetPixels32(planoPixeles);
        plano.Apply(false, true);

        planoCircular = CrearTextura(ResolucionLocal, "Minimapa circular");
        PrepararCirculo();
    }

    private static Texture2D CrearTextura(int lado, string nombre)
    {
        return new Texture2D(lado, lado, TextureFormat.RGBA32, false)
        {
            name = nombre,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    private void PrepararCirculo()
    {
        float radio = ResolucionLocal * 0.5f - 1f;
        for (int y = 0; y < ResolucionLocal; y++)
        {
            for (int x = 0; x < ResolucionLocal; x++)
            {
                int indice = y * ResolucionLocal + x;
                float distancia = Vector2.Distance(new Vector2(x, y), CentroLocal);
                interior[indice] = distancia <= radio - 2.5f;
                if (!interior[indice])
                {
                    Color32 color = Borde;
                    color.a = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radio + 0.5f - distancia));
                    pixelesLocales[indice] = color;
                }
            }
        }
    }

    private static Rect LimitesDelBarrio(Collider[] suelo)
    {
        var mapa = new Bounds();
        bool localizado = false;
        foreach (var superficie in suelo)
        {
            if (superficie == null || !superficie.enabled || !superficie.gameObject.activeInHierarchy)
                continue;

            if (localizado)
                mapa.Encapsulate(superficie.bounds);
            else
            {
                mapa = superficie.bounds;
                localizado = true;
            }
        }
        float lado = Mathf.Max(mapa.size.x, mapa.size.z);
        if (lado <= 1f)
            return new Rect(-52f, -52f, 148f, 148f);

        return new Rect(mapa.center.x - lado * 0.5f, mapa.center.z - lado * 0.5f, lado, lado);
    }

    private void PintarRectangulo(Color32[] pixeles, float xMin, float zMin, float xMax, float zMax, Color32 color)
    {
        int x0 = Mathf.Clamp(Mathf.FloorToInt((xMin - limites.xMin) / limites.width * Resolucion), 0, Resolucion);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((xMax - limites.xMin) / limites.width * Resolucion), 0, Resolucion);
        int y0 = Mathf.Clamp(Mathf.FloorToInt((zMin - limites.yMin) / limites.height * Resolucion), 0, Resolucion);
        int y1 = Mathf.Clamp(Mathf.CeilToInt((zMax - limites.yMin) / limites.height * Resolucion), 0, Resolucion);
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
                pixeles[y * Resolucion + x] = color;
        }
    }

    internal void Actualizar(TurnoReparto turno, Vector3 origen, Transform recarga, bool necesitaRecarga)
    {
        bool eligiendo = turno.Estado == TurnoReparto.Etapa.ElegirRuta;
        if (eligiendo)
        {
            if (!vistaPrevia)
            {
                turno.CopiarVistaPrevia(true, vistaAtajo);
                turno.CopiarVistaPrevia(false, vistaAvenida);
            }
            vistaPrevia = true;
            tieneRutaCalculada = false;
            return;
        }

        vistaPrevia = false;
        if (!turno.TieneObjetivo)
            return;

        Vector3 meta = necesitaRecarga && recarga != null ? recarga.position : turno.Objetivo;
        if (tieneRutaCalculada && objetivoDeRuta == meta &&
            (Time.time < volverACalcular || (origen - desdeUltimoCalculo).sqrMagnitude < 1.44f))
            return;

        desdeUltimoCalculo = origen;
        objetivoDeRuta = meta;
        volverACalcular = Time.time + 0.35f;
        tieneRutaCalculada = true;

        calles.BuscarRuta(origen, meta, ruta);
        if (ruta.Count > 0)
            ruta.Insert(0, origen);
        if (necesitaRecarga && recarga != null)
            return;

        turno.CopiarRecorridoPendiente(pendientes);
        if (ruta.Count > 0 && (ruta[ruta.Count - 1] - meta).sqrMagnitude < 0.16f)
        {
            for (int i = 1; i < pendientes.Count; i++)
                ruta.Add(pendientes[i]);
        }
        else
        {
            ruta.Clear();
            ruta.AddRange(pendientes);
        }
    }

    internal void Dibujar(TurnoReparto turno, Transform rem, Transform recarga, bool necesitaRecarga)
    {
        if (!Ampliado && !vistaPrevia)
        {
            DibujarLocal(turno, rem, recarga, necesitaRecarga);
            return;
        }

        const float margen = 9f;
        float disponible = Mathf.Min(Screen.width - 32f, Screen.height - 262f);
        float lado = Mathf.Clamp(disponible, 80f, 416f);
        float ancho = lado + margen * 2f;
        float alto = lado + 54f;
        float x = (Screen.width - ancho) * 0.5f;
        float y = Mathf.Max(84f, (Screen.height - alto - 30f) * 0.5f);
        var marco = new Rect(x, y, ancho, alto);
        HudDistrito.Caja(marco, HudDistrito.Fondo);
        HudDistrito.Caja(new Rect(x, y, ancho, 2f), Cian);
        HudDistrito.Escribir(new Rect(x + margen, y + 4f, ancho - 18f, 20f),
            vistaPrevia ? "RUTAS A NOCHE" : "MAPA DEL BARRIO", HudDistrito.Texto, 12, negrita: true);
        if (!vistaPrevia)
            HudDistrito.Escribir(new Rect(x + ancho - 25f, y + 4f, 16f, 20f), "M", Cian, 12, TextAnchor.MiddleRight);

        GUI.BeginGroup(new Rect(x + margen, y + 25f, lado, lado));
        try
        {
            GUI.DrawTexture(new Rect(0f, 0f, lado, lado), plano);
            if (vistaPrevia)
            {
                DibujarCamino(vistaAvenida, lado, Celeste, 4f);
                DibujarCamino(vistaAtajo, lado, Ambar, 2.5f);
            }
            else if (tieneRutaCalculada && turno.TieneObjetivo)
            {
                Color tinta = necesitaRecarga && recarga != null ? Ambar : Cian;
                DibujarCamino(ruta, lado, tinta, 3.5f);
            }

            Etiquetar(paradas[0], lado, "NOCHE");
            Etiquetar(paradas[1], lado, "24H");
            Etiquetar(paradas[2], lado, "LUNA");
            if (turno.TieneObjetivo && turno.TieneCruce)
                Pin(Proyectar(turno.Objetivo, lado), Cian, 8f);
            if (turno.TieneObjetivo || vistaPrevia)
                Pin(Proyectar(turno.ParadaFinal, lado), Rosa, 9f);
            if (recarga != null)
                Cruz(Proyectar(recarga.position, lado));
            IndicadorJugador(rem, lado);
            HudDistrito.Escribir(new Rect(lado - 20f, 3f, 14f, 16f), "N",
                HudDistrito.Texto, 12, TextAnchor.MiddleCenter, true);
        }
        finally
        {
            GUI.EndGroup();
        }

        float pie = y + lado + 29f;
        if (vistaPrevia)
        {
            HudDistrito.Escribir(new Rect(x + margen, pie, ancho * 0.5f - margen, 20f),
                "1  Atajo", Ambar, 12, negrita: true);
            HudDistrito.Escribir(new Rect(x + ancho * 0.5f, pie, ancho * 0.5f - margen, 20f),
                "2  Avenida", Celeste, 12, TextAnchor.MiddleRight, true);
        }
        else
        {
            HudDistrito.Escribir(new Rect(x + margen, pie, ancho - 2f * margen, 20f),
                "Ren", Jugador, 11, negrita: true);
            HudDistrito.Escribir(new Rect(x + margen, pie, ancho - 2f * margen, 20f),
                "Destino", Rosa, 11, TextAnchor.MiddleCenter, true);
            HudDistrito.Escribir(new Rect(x + margen, pie, ancho - 2f * margen, 20f),
                "+ Recarga", Ambar, 11, TextAnchor.MiddleRight, true);
        }
    }

    private void DibujarLocal(TurnoReparto turno, Transform rem, Transform recarga, bool necesitaRecarga)
    {
        Vector3 centro = rem.position;
        float origenX = (centro.x - AlcanceLocal * 0.5f - limites.xMin) * Resolucion / limites.width;
        float origenZ = (centro.z - AlcanceLocal * 0.5f - limites.yMin) * Resolucion / limites.height;
        float paso = AlcanceLocal * Resolucion / (limites.width * ResolucionLocal);
        for (int x = 0; x < ResolucionLocal; x++)
            columnas[x] = Mathf.FloorToInt(origenX + (x + 0.5f) * paso);

        for (int y = 0; y < ResolucionLocal; y++)
        {
            int fila = Mathf.FloorToInt(origenZ + (y + 0.5f) * paso);
            for (int x = 0; x < ResolucionLocal; x++)
            {
                int indice = y * ResolucionLocal + x;
                if (interior[indice])
                {
                    pixelesLocales[indice] = fila >= 0 && fila < Resolucion
                        && columnas[x] >= 0 && columnas[x] < Resolucion
                        ? planoPixeles[fila * Resolucion + columnas[x]] : FueraDelBarrio;
                }
            }
        }

        if (tieneRutaCalculada && turno.TieneObjetivo)
        {
            Color32 tinta = necesitaRecarga && recarga != null ? Ambar : Cian;
            for (int i = 1; i < ruta.Count; i++)
                TrazoLocal(ProyectarLocal(ruta[i - 1], centro), ProyectarLocal(ruta[i], centro), tinta, 1.35f);
        }
        if (turno.TieneObjetivo)
        {
            if (turno.TieneCruce)
            {
                Vector2 cruce = ProyectarLocal(turno.Objetivo, centro);
                TrazoLocal(cruce, cruce, Cian, 2.7f);
            }
            Vector2 destino = ProyectarLocal(turno.ParadaFinal, centro);
            TrazoLocal(destino, destino, Manzana, 4.6f);
            TrazoLocal(destino, destino, Rosa, 3.1f);
        }
        if (recarga != null)
        {
            Vector2 punto = ProyectarLocal(recarga.position, centro);
            TrazoLocal(punto, punto, Manzana, 5f);
            TrazoLocal(punto - Vector2.right * 3.5f, punto + Vector2.right * 3.5f, Ambar, 1.1f);
            TrazoLocal(punto - Vector2.up * 3.5f, punto + Vector2.up * 3.5f, Ambar, 1.1f);
        }

        Vector3 frente = rem.forward;
        var rumbo = new Vector2(frente.x, frente.z).normalized;
        Vector2 ancho = new Vector2(-rumbo.y, rumbo.x) * 4.5f;
        Vector2 punta = CentroLocal + rumbo * 6.5f;
        Vector2 atras = CentroLocal - rumbo * 4f;
        TrazoLocal(CentroLocal, CentroLocal, Manzana, 7.5f);
        TrazoLocal(atras + ancho, punta, Jugador, 1.45f);
        TrazoLocal(atras - ancho, punta, Jugador, 1.45f);
        TrazoLocal(CentroLocal, punta, Jugador, 1.25f);

        planoCircular.SetPixels32(pixelesLocales);
        planoCircular.Apply(false, false);
        float lado = Mathf.Clamp(Mathf.Round(Screen.height * 0.132f), 50f, DiametroMaximo);
        var rect = new Rect(Screen.width - lado - 16f, 90f, lado, lado);
        GUI.DrawTexture(rect, planoCircular);
        HudDistrito.Escribir(new Rect(rect.center.x - 7f, rect.y + 3f, 14f, 12f),
            "N", HudDistrito.Texto, 10, TextAnchor.MiddleCenter, true);
    }

    private static Vector2 ProyectarLocal(Vector3 posicion, Vector3 centro)
    {
        float escala = ResolucionLocal / AlcanceLocal;
        return CentroLocal + new Vector2(posicion.x - centro.x, posicion.z - centro.z) * escala;
    }

    private void TrazoLocal(Vector2 a, Vector2 b, Color32 tinta, float radio)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radio));
        int x1 = Mathf.Min(ResolucionLocal - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radio));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radio));
        int y1 = Mathf.Min(ResolucionLocal - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radio));
        Vector2 direccion = b - a;
        float longitud = Mathf.Max(direccion.sqrMagnitude, 0.0001f);
        float radioCuadrado = radio * radio;

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                int indice = y * ResolucionLocal + x;
                if (!interior[indice])
                    continue;

                Vector2 diferencia = new Vector2(x, y) - a;
                float t = Mathf.Clamp01(Vector2.Dot(diferencia, direccion) / longitud);
                if ((diferencia - direccion * t).sqrMagnitude <= radioCuadrado)
                    pixelesLocales[indice] = tinta;
            }
        }
    }

    private void Etiquetar(Vector3 posicion, float lado, string nombre)
    {
        Vector2 p = Proyectar(posicion, lado);
        HudDistrito.Escribir(new Rect(p.x + 7f, p.y - 9f, 56f, 18f), nombre,
            HudDistrito.Texto, 12, negrita: true);
    }

    private Vector2 Proyectar(Vector3 posicion, float lado)
    {
        return new Vector2((posicion.x - limites.xMin) / limites.width * lado,
            (limites.yMax - posicion.z) / limites.height * lado);
    }

    private void DibujarCamino(List<Vector3> puntos, float lado, Color color, float grosor)
    {
        for (int i = 1; i < puntos.Count; i++)
        {
            Vector2 a = Proyectar(puntos[i - 1], lado);
            Vector2 b = Proyectar(puntos[i], lado);
            Linea(a, b, color, grosor);
            HudDistrito.Caja(new Rect(b.x - grosor * 0.5f, b.y - grosor * 0.5f, grosor, grosor), color);
        }
    }

    private void IndicadorJugador(Transform rem, float lado)
    {
        Vector2 p = Proyectar(rem.position, lado);
        Vector3 frente = rem.forward;
        var rumbo = new Vector2(frente.x, -frente.z).normalized;
        Vector2 ancho = new Vector2(-rumbo.y, rumbo.x) * 4f;
        Vector2 punta = p + rumbo * 6f;
        Vector2 baseFlecha = p - rumbo * 4f;
        Pin(p, Jugador, 5f);
        Linea(baseFlecha + ancho, punta, Jugador, 2f);
        Linea(baseFlecha - ancho, punta, Jugador, 2f);
    }

    private static void Pin(Vector2 p, Color color, float lado)
    {
        float mitad = lado * 0.5f;
        HudDistrito.Caja(new Rect(p.x - mitad - 1.5f, p.y - mitad - 1.5f, lado + 3f, lado + 3f), HudDistrito.Fondo);
        HudDistrito.Caja(new Rect(p.x - mitad, p.y - mitad, lado, lado), color);
    }

    private static void Cruz(Vector2 p)
    {
        Pin(p, HudDistrito.Fondo, 9f);
        HudDistrito.Caja(new Rect(p.x - 4f, p.y - 1f, 8f, 2f), Ambar);
        HudDistrito.Caja(new Rect(p.x - 1f, p.y - 4f, 2f, 8f), Ambar);
    }

    private static void Linea(Vector2 a, Vector2 b, Color color, float grosor)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.01f)
            return;

        Matrix4x4 anterior = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        HudDistrito.Caja(new Rect(a.x, a.y - grosor * 0.5f, d.magnitude, grosor), color);
        GUI.matrix = anterior;
    }

    internal void Liberar()
    {
        Object.Destroy(planoCircular);
        Object.Destroy(plano);
    }
}
