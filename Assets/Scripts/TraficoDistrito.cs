using System.Collections.Generic;
using UnityEngine;

public sealed class TraficoDistrito : MonoBehaviour
{
    private const float DistanciaMinimaJugador = 16f;
    private const float DistanciaEntreAutos = 8f;
    private const float EspacioAntesDelCruce = 1.95f;
    private const float EspacioAlSalirDelCruce = 2f;
    private const float Frenado = 7f;

    private readonly List<AutoTrafico> autos = new List<AutoTrafico>();
    private readonly Dictionary<Collider, AutoTrafico> porCollider = new Dictionary<Collider, AutoTrafico>();
    private readonly Dictionary<Vector3, AutoTrafico> crucesOcupados = new Dictionary<Vector3, AutoTrafico>();
    private readonly Collider[] contactos = new Collider[24];
    private DistritoMisiones distrito;
    private CharacterController ren;
    private CharacterController scooter;
    private ModeloMiataTrafico.Pieza[] piezasMiata;
    private CarrilesTrafico carriles;
    private int maximo;
    private float intervalo;
    private float hastaElProximo;

    private CharacterController Jugador => ren.enabled || scooter == null ? ren : scooter;

    internal void Configurar(DistritoMisiones distrito, RedCalles red, List<Transform> piezas,
        RemMovimiento rem, ScooterConduccion vehiculo)
    {
        this.distrito = distrito;
        ren = rem.GetComponent<CharacterController>();
        scooter = vehiculo != null ? vehiculo.RaizFisica.GetComponent<CharacterController>() : null;
        if (ren == null)
            return;

        piezasMiata = ModeloMiataTrafico.Cargar();
        if (piezasMiata == null)
            return;

        var estacionados = new List<Transform>();
        foreach (var pieza in piezas)
        {
            if (!pieza.gameObject.activeInHierarchy
                || !pieza.name.StartsWith("04_Roadster_Faros", System.StringComparison.Ordinal))
                continue;
            estacionados.Add(pieza);
            pieza.gameObject.SetActive(false);
        }

        Physics.SyncTransforms();
        carriles = new CarrilesTrafico(red.Tramos, pose => Libre(pose, null, ignorarActores: true, out _));
        if (carriles.Rectas.Count == 0)
        {
            foreach (var auto in estacionados)
                auto.gameObject.SetActive(true);
            return;
        }

        ren.gameObject.AddComponent<ContactoTrafico>().Trafico = this;
        if (scooter != null)
            scooter.gameObject.AddComponent<ContactoTrafico>().Trafico = this;
    }

    internal void Iniciar(DificultadRitmo modo)
    {
        if (carriles == null || carriles.Rectas.Count == 0)
            return;

        var ajuste = ModoDistrito.Trafico(modo);
        maximo = ajuste.maximo;
        intervalo = ajuste.intervalo;
        hastaElProximo = intervalo;
        crucesOcupados.Clear();
        foreach (var auto in autos)
            auto.Cuerpo.gameObject.SetActive(false);

        for (int i = 0; i < ajuste.inicial; i++)
        {
            if (i == 0 && Generar(42f))
                continue;
            if (!Generar())
                break;
        }
    }

    private void FixedUpdate()
    {
        if (maximo == 0 || distrito.ExploracionPausada)
            return;

        float tiempo = Time.fixedDeltaTime;
        int activos = 0;
        foreach (var auto in autos)
        {
            if (!auto.Activo)
                continue;

            RevisarSeparacion(auto);
            Avanzar(auto, tiempo);
            if (auto.TiempoBloqueado > 8f
                && (auto.Cuerpo.position - ren.transform.position).sqrMagnitude > 55f * 55f)
            {
                SoltarCruce(auto);
                auto.Cuerpo.gameObject.SetActive(false);
                continue;
            }
            activos++;
        }

        if (activos < maximo && (hastaElProximo -= tiempo) <= 0f)
            hastaElProximo = Generar() ? intervalo : 1f;
    }

    private bool Generar(float distanciaMaxima = float.PositiveInfinity)
    {
        for (int i = 0; i < 36; i++)
        {
            var tramo = carriles.Rectas[Random.Range(0, carriles.Rectas.Count)];
            float avance = tramo.Longitud * Random.Range(0.25f, 0.6f);
            Pose pose = tramo.Evaluar(avance);
            float distancia = (pose.position - ren.transform.position).sqrMagnitude;
            if (distancia < DistanciaMinimaJugador * DistanciaMinimaJugador
                || distancia > distanciaMaxima * distanciaMaxima
                || autos.Exists(auto => auto.Activo && (auto.Cuerpo.position - pose.position).sqrMagnitude
                    < DistanciaEntreAutos * DistanciaEntreAutos)
                || !Libre(pose, null, ignorarActores: false, out _))
                continue;

            AutoTrafico disponible = autos.Find(auto => !auto.Activo);
            if (disponible == null)
            {
                disponible = new AutoTrafico(transform, piezasMiata);
                autos.Add(disponible);
                porCollider.Add(disponible.Caja, disponible);
            }
            disponible.Salir(tramo, avance, pose);
            Physics.SyncTransforms();
            return true;
        }
        return false;
    }

    private void Avanzar(AutoTrafico auto, float tiempo)
    {
        var tramo = auto.Tramo;
        if (auto.SaliendoDelCruce && auto.Avance >= EspacioAlSalirDelCruce)
            SoltarCruce(auto);

        float limite = tramo.Longitud;
        bool girando = tramo.EsCurva || (auto.Siguiente.EsCurva && limite - auto.Avance < 3.5f);
        float objetivo = girando ? 2.6f : auto.VelocidadCrucero;
        if (auto.Siguiente.Cruce is Vector3 cruce)
        {
            float ceda = limite - EspacioAntesDelCruce;
            if (auto.Avance >= ceda - 1.65f && !ReservarCruce(auto, cruce))
            {
                limite = ceda;
                objetivo = Mathf.Min(objetivo, Mathf.Sqrt(2f * Frenado * Mathf.Max(0f, ceda - auto.Avance)));
            }
        }
        auto.Velocidad = Mathf.MoveTowards(auto.Velocidad, objetivo, (objetivo > auto.Velocidad ? 3f : Frenado) * tiempo);
        float avance = Mathf.Min(limite, auto.Avance + auto.Velocidad * tiempo);
        if (avance <= auto.Avance + 0.0001f)
        {
            auto.TiempoBloqueado += tiempo;
            return;
        }

        Pose pose = tramo.Evaluar(avance);
        if (!Libre(pose, auto, ignorarActores: false, out bool tocaJugador))
        {
            if (tocaJugador)
                AplicarChoque(auto);
            auto.Velocidad = 0f;
            auto.TiempoBloqueado += tiempo;
            return;
        }

        auto.Cuerpo.Move(pose.position, pose.rotation);
        auto.Avance = avance;
        auto.TiempoBloqueado = 0f;
        if (avance >= tramo.Longitud - 0.0001f)
        {
            auto.SaliendoDelCruce |= tramo.Cruce.HasValue;
            auto.TomarTramo(auto.Siguiente);
        }
    }

    private bool Libre(Pose pose, AutoTrafico propio, bool ignorarActores, out bool tocaJugador)
    {
        int total = Physics.OverlapBoxNonAlloc(pose.position + AutoTrafico.CentroCaja,
            AutoTrafico.MediaCaja, contactos, pose.rotation, ~0, QueryTriggerInteraction.Ignore);
        tocaJugador = false;
        bool libre = total < contactos.Length;
        Transform cuerpoJugador = Jugador.transform;
        for (int i = 0; i < total; i++)
        {
            Collider collider = contactos[i];
            if (propio != null && collider == propio.Caja)
                continue;
            Transform forma = collider.transform;
            if (ignorarActores && (forma.IsChildOf(ren.transform)
                || (scooter != null && forma.IsChildOf(scooter.transform))))
                continue;
            libre = false;
            tocaJugador |= !ignorarActores && forma.IsChildOf(cuerpoJugador);
        }
        return libre;
    }

    private bool ReservarCruce(AutoTrafico auto, Vector3 cruce)
    {
        if (crucesOcupados.TryGetValue(cruce, out var otro))
            return otro == auto;

        crucesOcupados.Add(cruce, auto);
        auto.Reserva = cruce;
        return true;
    }

    private void SoltarCruce(AutoTrafico auto)
    {
        if (auto.Reserva is Vector3 cruce)
            crucesOcupados.Remove(cruce);
        auto.Reserva = null;
        auto.SaliendoDelCruce = false;
    }

    internal void ChoqueDelJugador(CharacterController controlador, Collider collider)
    {
        if (controlador == Jugador && porCollider.TryGetValue(collider, out var auto))
            AplicarChoque(auto);
    }

    private void AplicarChoque(AutoTrafico auto)
    {
        if (auto.TocaJugador || distrito.ExploracionPausada)
            return;
        auto.TocaJugador = true;
        distrito.ChoqueConTrafico();
    }

    private void RevisarSeparacion(AutoTrafico auto)
    {
        if (!auto.TocaJugador)
            return;

        Bounds piloto = Jugador.bounds;
        Bounds carro = auto.Caja.bounds;
        Vector3 cerca = auto.Caja.ClosestPoint(piloto.center);
        float radio = Mathf.Max(piloto.extents.x, piloto.extents.z) + 0.3f;
        bool mismaAltura = piloto.min.y <= carro.max.y + 0.15f && piloto.max.y >= carro.min.y - 0.15f;
        auto.TocaJugador = mismaAltura && Vector3.ProjectOnPlane(cerca - piloto.center, Vector3.up).sqrMagnitude <= radio * radio;
    }

    private void LateUpdate()
    {
        if (maximo == 0 || distrito.ExploracionPausada)
            return;
        foreach (var auto in autos)
        {
            if (auto.Activo)
                auto.Animar(Time.deltaTime);
        }
    }

    private void OnDestroy()
    {
        ModeloMiataTrafico.Liberar(piezasMiata);
    }
}
