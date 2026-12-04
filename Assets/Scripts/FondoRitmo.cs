using UnityEngine;
using UnityEngine.UI;

public sealed class FondoRitmo : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper malla)
    {
        malla.Clear();
        Rect area = rectTransform.rect;
        var d = new MallaRitmo(malla, area);
        d.Cuadro(0, 0, area.width, area.height, InterfazRitmo.Fondo);
        d.Forma(new Vector2(630, 0), new Vector2(1280, 0),
            new Vector2(1280, 510), new Vector2(1095, 510),
            new Color32(18, 31, 53, 255), new Color32(8, 15, 29, 255));
        d.Forma(new Vector2(0, 462), new Vector2(296, 720),
            new Vector2(0, 720), new Vector2(0, 720),
            new Color32(12, 27, 40, 255), new Color32(12, 27, 40, 255));
        for (int i = 0; i < 15; i++)
        {
            float x = 755 + i * 32f;
            d.Linea(x, 0, x + 315, 360, i == 6 ? 2f : 1f,
                i == 6 ? new Color32(42, 125, 132, 105) : new Color32(71, 126, 155, 40));
        }
        d.Cuadro(42, 692, 1196, 1, InterfazRitmo.Borde);
        d.Cuadro(42, 692, 72, 2, InterfazRitmo.Cian);
        d.Cuadro(1175, 692, 63, 2, new Color32(111, 81, 176, 255));
    }
}

internal readonly struct MallaRitmo
{
    private readonly VertexHelper malla;
    private readonly Rect area;

    public MallaRitmo(VertexHelper malla, Rect area)
    {
        this.malla = malla;
        this.area = area;
    }

    public void Cuadro(float x, float y, float w, float h, Color color)
    {
        if (w <= 0f || h <= 0f)
            return;

        Forma(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h),
            new Vector2(x, y + h), color, color);
    }

    public void Linea(float x1, float y1, float x2, float y2, float ancho, Color color)
    {
        var a = new Vector2(x1, y1);
        var b = new Vector2(x2, y2);
        Vector2 v = (b - a).normalized;
        Vector2 delta = new Vector2(-v.y, v.x) * (ancho * 0.5f);
        Forma(a - delta, b - delta, b + delta, a + delta, color, color);
    }

    public void Forma(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color arriba, Color abajo)
    {
        int i = malla.currentVertCount;
        Agregar(a, arriba);
        Agregar(b, arriba);
        Agregar(c, abajo);
        Agregar(d, abajo);
        malla.AddTriangle(i, i + 1, i + 2);
        malla.AddTriangle(i, i + 2, i + 3);
    }

    private void Agregar(Vector2 p, Color color)
    {
        malla.AddVert(new Vector3(area.xMin + p.x, area.yMax - p.y), color, Vector2.zero);
    }
}
