using UnityEngine;

internal sealed class RivalDelDistrito
{
    private static readonly int Paso = Animator.StringToHash("PasoRival");
    private readonly Transform modelo;
    private readonly Vector3 zona;
    private readonly Vector3 patrulla;
    private readonly Quaternion orientacionModelo;
    private readonly Animator animador;
    private readonly bool tienePaso;
    private bool ida;
    private float rapidezDePartida = 1f;

    public bool Policia { get; }
    public CancionRitmo Pista { get; private set; }
    public bool SigueAlJugador { get; private set; }

    public void ConfigurarPartida(float rapidez, CancionRitmo pista)
    {
        rapidezDePartida = rapidez;
        Pista = pista;
    }

    public RivalDelDistrito(Transform modelo, bool policia, Vector3 zona, Vector3 patrulla)
    {
        this.modelo = modelo;
        this.zona = zona;
        this.patrulla = patrulla;
        Policia = policia;
        orientacionModelo = modelo.rotation;
        animador = modelo.GetComponentInChildren<Animator>();
        tienePaso = animador != null && animador.runtimeAnimatorController != null
            && System.Array.Exists(animador.parameters, p => p.nameHash == Paso
                && p.type == AnimatorControllerParameterType.Float);
        Reubicar();
    }

    public void Reubicar()
    {
        SigueAlJugador = false;
        if (modelo != null)
            modelo.SetPositionAndRotation(zona - patrulla, orientacionModelo);
        AnimarPaso(0f, 0f);
        ida = true;
    }

    public void Patrullar(Vector3 jugador, float tiempo, bool puedeSeguir)
    {
        SigueAlJugador = false;
        if (modelo == null || !modelo.gameObject.activeInHierarchy)
            return;

        Vector3 actual = modelo.position;
        SigueAlJugador = puedeSeguir && (jugador - actual).sqrMagnitude < 4.4f * 4.4f
            && (zona - actual).sqrMagnitude < 7f * 7f;
        Vector3 objetivo = SigueAlJugador ? jugador : zona + (ida ? patrulla : -patrulla);
        objetivo.y = actual.y;
        Vector3 hacia = objetivo - actual;

        if (hacia.sqrMagnitude < 0.075f)
        {
            if (!SigueAlJugador)
                ida = !ida;
            AnimarPaso(0f, tiempo);
            return;
        }

        float velocidad = SigueAlJugador ? (Policia ? 3.1f : 3.35f) : (Policia ? 1.25f : 1.65f);
        velocidad *= rapidezDePartida;
        Vector3 siguiente = Vector3.MoveTowards(actual, objetivo, velocidad * tiempo);
        Vector3 altura = Vector3.up * 0.42f;
        if (!Physics.Linecast(actual + altura, siguiente + altura, ~0, QueryTriggerInteraction.Ignore))
            modelo.position = DistritoMisiones.Suelo(siguiente);

        Quaternion giro = Quaternion.LookRotation(hacia) * orientacionModelo;
        modelo.rotation = Quaternion.RotateTowards(modelo.rotation, giro, 540f * tiempo);
        float recorrido = Vector3.ProjectOnPlane(modelo.position - actual, Vector3.up).magnitude;
        AnimarPaso(tiempo > 0f ? recorrido / tiempo : 0f, tiempo);
    }

    private void AnimarPaso(float velocidad, float tiempo)
    {
        if (!tienePaso || animador == null)
            return;

        float pasoBase = velocidad / rapidezDePartida;
        float paso = Mathf.Clamp01(pasoBase / (Policia ? 1.25f : 1.65f));
        if (Policia)
            animador.speed = Mathf.Clamp(velocidad / 1.25f, 0.68f, 2.2f);
        else
        {
            paso += Mathf.InverseLerp(1.65f, 3.35f, pasoBase);
            animador.speed = rapidezDePartida;
        }

        if (tiempo > 0f)
            animador.SetFloat(Paso, paso, 0.12f, tiempo);
        else
            animador.SetFloat(Paso, paso);
    }

    public bool Toca(Vector3 anterior, Vector3 actual)
    {
        return modelo != null && modelo.gameObject.activeInHierarchy
            && Mathf.Abs(actual.y - modelo.position.y) < 2.05f
            && DistritoMisiones.DistanciaAlRecorrido(modelo.position, anterior, actual)
                < (Policia ? 0.78f : 0.92f);
    }
}
