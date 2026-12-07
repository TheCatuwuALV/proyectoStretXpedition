using UnityEngine;

public sealed class RecargaDelDistrito : MonoBehaviour
{
    private const float TiempoDeReposicion = 16f;
    private DistritoMisiones distrito;
    private CapsuleCollider sensor;
    private SenalDelDistrito senal;
    private float reponerDesde;

    internal Transform Modelo { get; private set; }
    internal bool Disponible => sensor.enabled && Modelo.gameObject.activeInHierarchy;

    internal static RecargaDelDistrito Crear(DistritoMisiones distrito, Transform modelo, float radio, Color color)
    {
        // El modelo FBX puede estar girado. El sensor se coloca vertical sobre la calle.
        var zona = new GameObject("Trigger de recarga");
        zona.SetActive(false);
        zona.transform.SetParent(distrito.transform, false);
        zona.transform.position = modelo.position;

        var cuerpo = zona.AddComponent<Rigidbody>();
        cuerpo.isKinematic = true;
        cuerpo.useGravity = false;

        var sensor = zona.AddComponent<CapsuleCollider>();
        sensor.isTrigger = true;
        sensor.radius = radio;
        sensor.height = 2.6f;
        sensor.center = Vector3.up * 0.9f;

        var recarga = zona.AddComponent<RecargaDelDistrito>();
        recarga.distrito = distrito;
        recarga.sensor = sensor;
        recarga.Modelo = modelo;
        recarga.senal = new SenalDelDistrito(zona.transform, "Recarga de batería", modelo.position, radio,
            color, iluminar: true);
        recarga.Mostrar(true);
        zona.SetActive(true);
        return recarga;
    }

    private void OnTriggerEnter(Collider otro) => distrito.IntentarRecargar(this, otro);

    private void OnTriggerStay(Collider otro) => distrito.IntentarRecargar(this, otro);

    internal void Consumir()
    {
        reponerDesde = Time.time + TiempoDeReposicion;
        Mostrar(false);
    }

    internal void Actualizar(float reloj)
    {
        if (!sensor.enabled && reloj >= reponerDesde)
            Mostrar(true);

        senal.Actualizar(reloj);
    }

    private void Mostrar(bool visible)
    {
        sensor.enabled = visible;
        Modelo.gameObject.SetActive(visible);
        senal.Mostrar(visible);
    }
}
