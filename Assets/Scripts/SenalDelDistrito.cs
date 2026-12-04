using UnityEngine;
using UnityEngine.Rendering;

internal sealed class SenalDelDistrito
{
    private readonly Transform raiz;
    private readonly LineRenderer circulo;
    private readonly LineRenderer poste;
    private readonly Light luz;
    private readonly float radio;
    private Color color;

    public SenalDelDistrito(Transform padre, string nombre, Vector3 punto, float radio, Color color,
        bool iluminar = false)
    {
        this.radio = radio;
        raiz = new GameObject(nombre).transform;
        raiz.SetParent(padre, false);

        var material = Resources.Load<Material>("StreetXpeditionSenalDistrito");
        if (material != null)
        {
            circulo = Linea("Anillo", raiz, material, 0.055f);
            circulo.loop = true;
            var contorno = new Vector3[64];
            for (int i = 0; i < contorno.Length; i++)
            {
                float angulo = 2f * Mathf.PI * i / contorno.Length;
                contorno[i] = new Vector3(Mathf.Cos(angulo) * radio, 0.03f, Mathf.Sin(angulo) * radio);
            }
            circulo.positionCount = contorno.Length;
            circulo.SetPositions(contorno);

            poste = Linea("Baliza", raiz, material, 0.045f);
            poste.positionCount = 2;
            poste.SetPositions(new[] { Vector3.up * 0.05f, Vector3.up * 2.8f });
        }

        if (iluminar)
        {
            var reflejo = new GameObject("Luz de recarga");
            reflejo.transform.SetParent(raiz, false);
            reflejo.transform.localPosition = Vector3.up * 0.75f;
            luz = reflejo.AddComponent<Light>();
            luz.type = LightType.Point;
            luz.range = 3.8f;
            luz.shadows = LightShadows.None;
        }

        Mover(punto, color);
    }

    private static LineRenderer Linea(string nombre, Transform padre, Material material, float ancho)
    {
        var obj = new GameObject(nombre);
        obj.transform.SetParent(padre, false);
        var linea = obj.AddComponent<LineRenderer>();
        linea.useWorldSpace = false;
        linea.sharedMaterial = material;
        linea.widthMultiplier = ancho;
        linea.shadowCastingMode = ShadowCastingMode.Off;
        linea.receiveShadows = false;
        return linea;
    }

    public void Mover(Vector3 punto, Color nuevoColor)
    {
        raiz.position = punto;
        color = nuevoColor;
        if (luz != null)
            luz.color = nuevoColor;
    }

    public void Mostrar(bool visible)
    {
        raiz.gameObject.SetActive(visible);
    }

    public void Actualizar(float reloj)
    {
        if (!raiz.gameObject.activeInHierarchy)
            return;

        float pulso = 0.5f + 0.5f * Mathf.Sin(reloj * 4f);
        if (luz != null)
            luz.intensity = Mathf.Lerp(1.3f, 2.6f, pulso);
        if (circulo == null)
            return;

        Color luminoso = color;
        luminoso.a = Mathf.Lerp(0.62f, 1f, pulso);
        circulo.startColor = luminoso;
        circulo.endColor = luminoso;
        circulo.widthMultiplier = 0.052f + 0.021f * pulso;
        poste.startColor = new Color(color.r, color.g, color.b, 0.64f);
        poste.endColor = new Color(color.r, color.g, color.b, 0f);
        poste.SetPosition(1, Vector3.up * (2f + radio * 0.45f));
    }
}
