using UnityEngine;
using UnityEngine.UI;

public sealed class FondoInicioDistrito : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        var forma = new MallaRitmo(vertices, rectTransform.rect);
        forma.Forma(new Vector2(0, 0), new Vector2(1280, 0), new Vector2(1280, 720),
            new Vector2(0, 720), new Color32(5, 21, 37, 33), new Color32(4, 17, 31, 180));

        forma.Forma(new Vector2(856, 0), new Vector2(1280, 0), new Vector2(1280, 720),
            new Vector2(715, 720), new Color32(12, 39, 63, 224), new Color32(8, 25, 46, 248));
        forma.Linea(856, 0, 715, 720, 1.5f, new Color32(121, 226, 255, 145));
        forma.Linea(866, 0, 725, 720, 1, new Color32(133, 225, 255, 55));

        forma.Forma(new Vector2(0, 263), new Vector2(635, 263), new Vector2(664, 445),
            new Vector2(0, 445), new Color32(6, 19, 35, 72), new Color32(6, 19, 35, 114));
        forma.Cuadro(57, 445, 121, 2, new Color32(113, 221, 255, 228));
        forma.Cuadro(190, 445, 32, 2, new Color32(255, 111, 172, 168));
    }
}
