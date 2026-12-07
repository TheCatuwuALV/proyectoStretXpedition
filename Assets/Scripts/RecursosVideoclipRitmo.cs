using UnityEngine;

public sealed class RecursosVideoclipRitmo : ScriptableObject
{
    [SerializeField] private GameObject policia;
    [SerializeField] private GameObject perro;
    [SerializeField] private Material paletaRivales;

    internal GameObject Modelo(ZonaRitmo zona) => zona == ZonaRitmo.Policia ? policia : perro;
    internal Material PaletaRivales => paletaRivales;
}
