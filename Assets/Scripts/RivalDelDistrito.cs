using UnityEngine;

internal sealed class RivalDelDistrito
{
    private readonly Transform modelo;
    private readonly Vector3 zona;
    private readonly Vector3 patrulla;
    private readonly Quaternion orientacionModelo;
    private bool ida;

    public bool Policia { get; }

    public RivalDelDistrito(Transform modelo, bool policia, Vector3 zona, Vector3 patrulla)
    {
        this.modelo = modelo;
        this.zona = zona;
        this.patrulla = patrulla;
        Policia = policia;
        orientacionModelo = modelo.rotation;
        Reubicar();
    }

    public void Reubicar()
    {
        if (modelo != null)
            modelo.SetPositionAndRotation(zona - patrulla, orientacionModelo);
        ida = true;
    }

    public void Patrullar(Vector3 jugador, float tiempo, bool puedeSeguir)
    {
        if (modelo == null || !modelo.gameObject.activeInHierarchy)
            return;

        Vector3 actual = modelo.position;
        bool siguiendo = puedeSeguir && (jugador - actual).sqrMagnitude < 4.4f * 4.4f
            && (zona - actual).sqrMagnitude < 7f * 7f;
        Vector3 objetivo = siguiendo ? jugador : zona + (ida ? patrulla : -patrulla);
        objetivo.y = actual.y;
        Vector3 hacia = objetivo - actual;

        if (hacia.sqrMagnitude < 0.075f)
        {
            if (!siguiendo)
                ida = !ida;
            return;
        }

        float velocidad = siguiendo ? (Policia ? 3.1f : 3.35f) : (Policia ? 1.25f : 1.65f);
        Vector3 siguiente = Vector3.MoveTowards(actual, objetivo, velocidad * tiempo);
        Vector3 altura = Vector3.up * 0.42f;
        if (!Physics.Linecast(actual + altura, siguiente + altura, ~0, QueryTriggerInteraction.Ignore))
            modelo.position = DistritoMisiones.Suelo(siguiente);

        Quaternion giro = Quaternion.LookRotation(hacia) * orientacionModelo;
        modelo.rotation = Quaternion.RotateTowards(modelo.rotation, giro, 540f * tiempo);
    }

    public bool Toca(Vector3 anterior, Vector3 actual)
    {
        return modelo != null && modelo.gameObject.activeInHierarchy
            && Mathf.Abs(actual.y - modelo.position.y) < 2.05f
            && DistritoMisiones.DistanciaAlRecorrido(modelo.position, anterior, actual)
                < (Policia ? 0.78f : 0.92f);
    }
}
