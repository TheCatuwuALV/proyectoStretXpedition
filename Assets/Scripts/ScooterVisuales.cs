using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class ScooterVisuales
{
    private readonly Transform delantera;
    private readonly Transform trasera;
    private readonly Transform direccion;
    private readonly Quaternion rotacionDelantera;
    private readonly Quaternion rotacionTrasera;
    private readonly Quaternion rotacionDireccion;
    private readonly Vector3 ejeDelantero;
    private readonly Vector3 ejeTrasero;
    private readonly Vector3 ejeDireccion;
    private readonly float radioRueda;
    private readonly ParticleSystem polvo;
    private float vuelta;

    public Transform Pivote { get; }
    public float Viraje { get; private set; }

    public ScooterVisuales(Transform pivote, Transform delantera, Transform trasera,
        Transform direccion, float radioRueda)
    {
        Pivote = pivote;
        this.delantera = delantera;
        this.trasera = trasera;
        this.direccion = direccion;
        this.radioRueda = radioRueda;

        rotacionDelantera = delantera.localRotation;
        rotacionTrasera = trasera.localRotation;
        ejeDelantero = delantera.InverseTransformDirection(pivote.right);
        ejeTrasero = trasera.InverseTransformDirection(pivote.right);
        if (direccion != null)
        {
            rotacionDireccion = direccion.localRotation;
            ejeDireccion = direccion.InverseTransformDirection(pivote.up);
        }

        var material = Resources.Load<Material>("StreetXpeditionPolvoScooter");
        if (material == null)
        {
            Debug.LogWarning("Falta el material StreetXpeditionPolvoScooter del paquete.", pivote);
            return;
        }

        var emisor = new GameObject("Polvo de la rueda");
        emisor.SetActive(false);
        emisor.transform.SetParent(pivote, false);
        polvo = emisor.AddComponent<ParticleSystem>();

        var main = polvo.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.57f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.19f, 0.42f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.60f, 0.58f, 0.55f, 0.60f), new Color(0.88f, 0.80f, 0.68f, 0.76f));
        main.maxParticles = 48;

        var emision = polvo.emission;
        emision.rateOverTime = 0f;

        var forma = polvo.shape;
        forma.enabled = true;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 16f;
        forma.radius = 0.09f;

        var tamano = polvo.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(2f,
            AnimationCurve.EaseInOut(0f, 0.43f, 1f, 1f));

        var opacidad = polvo.colorOverLifetime;
        opacidad.enabled = true;
        var degradado = new Gradient();
        degradado.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.79f, 0.25f),
                new GradientAlphaKey(0f, 1f) });
        opacidad.color = degradado;

        var renderer = polvo.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        });
        emisor.SetActive(true);
        polvo.Play();
    }

    public void Actualizar(float avance, float viraje, float rapidez, float intensidadPolvo, float tiempo)
    {
        Viraje = Mathf.MoveTowards(Viraje, viraje, 3.6f * tiempo);
        Pivote.localRotation = Quaternion.Euler(1.7f * rapidez, 0f, -12f * Viraje);

        if (direccion != null)
            direccion.localRotation = rotacionDireccion * Quaternion.AngleAxis(24f * Viraje, ejeDireccion);

        vuelta = Mathf.Repeat(vuelta + Mathf.Rad2Deg * avance / radioRueda, 360f);
        delantera.localRotation = rotacionDelantera * Quaternion.AngleAxis(vuelta, ejeDelantero);
        trasera.localRotation = rotacionTrasera * Quaternion.AngleAxis(vuelta, ejeTrasero);

        if (polvo == null)
            return;

        Vector3 atras = -Pivote.forward;
        Vector3 contacto = trasera.position + Vector3.up * (0.07f - radioRueda) + atras * 0.09f;
        polvo.transform.SetPositionAndRotation(contacto,
            Quaternion.LookRotation(atras + 0.25f * Vector3.up));
        var emision = polvo.emission;
        emision.rateOverTime = intensidadPolvo * 43f;
    }

    public void DetenerPolvo()
    {
        if (polvo == null)
            return;

        var emision = polvo.emission;
        emision.rateOverTime = 0f;
    }
}
