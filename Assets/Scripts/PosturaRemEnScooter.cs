using UnityEngine;

internal sealed class PosturaRemEnScooter
{
    private readonly Transform rem;
    private readonly Animator animador;
    private readonly Transform columna;
    private readonly Transform[] huesos;
    private readonly Pose[] reposo;
    private readonly Pose[] entrada;
    private readonly Extremidad brazoIzquierdo;
    private readonly Extremidad brazoDerecho;
    private readonly Extremidad piernaIzquierda;
    private readonly Extremidad piernaDerecha;
    private readonly Transform manoIzquierda;
    private readonly Transform manoDerecha;
    private readonly Transform pieIzquierdo;
    private readonly Transform pieDerecho;
    private bool animadorEstabaActivo;

    public bool PuedePosar { get; }

    public PosturaRemEnScooter(Transform rem, Transform[] piezas)
    {
        this.rem = rem;
        animador = rem.GetComponentInChildren<Animator>();
        var rig = rem.GetComponentsInChildren<Transform>(true);
        Transform cadera = ScooterConduccion.BuscarPieza(rig, "Hips");
        columna = ScooterConduccion.BuscarPieza(rig, "Spine");
        brazoIzquierdo = new Extremidad(rig, "LeftUpperArm", "LeftLowerArm", "LeftHand", rem);
        brazoDerecho = new Extremidad(rig, "RightUpperArm", "RightLowerArm", "RightHand", rem);
        piernaIzquierda = new Extremidad(rig, "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", rem);
        piernaDerecha = new Extremidad(rig, "RightUpperLeg", "RightLowerLeg", "RightFoot", rem);
        manoIzquierda = ScooterConduccion.BuscarPieza(piezas, "Mano_Izquierda");
        manoDerecha = ScooterConduccion.BuscarPieza(piezas, "Mano_Derecha");
        pieIzquierdo = ScooterConduccion.BuscarPieza(piezas, "Pie_Izquierdo");
        pieDerecho = ScooterConduccion.BuscarPieza(piezas, "Pie_Derecho");

        PuedePosar = cadera != null && columna != null
            && brazoIzquierdo.Valida && brazoDerecho.Valida
            && piernaIzquierda.Valida && piernaDerecha.Valida
            && manoIzquierda != null && manoDerecha != null
            && pieIzquierdo != null && pieDerecho != null;
        if (!PuedePosar)
            return;

        huesos = cadera.GetComponentsInChildren<Transform>(true);
        reposo = new Pose[huesos.Length];
        entrada = new Pose[huesos.Length];
        for (int i = 0; i < huesos.Length; i++)
            reposo[i] = new Pose(huesos[i].localPosition, huesos[i].localRotation);
    }

    public void TomarControl()
    {
        if (animador != null && animador.runtimeAnimatorController != null)
        {
            foreach (var parametro in animador.parameters)
            {
                if (parametro.name == "Marcha" && parametro.type == AnimatorControllerParameterType.Float)
                    animador.SetFloat(parametro.nameHash, 0f);
                else if (parametro.name == "Caminando" && parametro.type == AnimatorControllerParameterType.Bool)
                    animador.SetBool(parametro.nameHash, false);
            }
        }

        if (!PuedePosar)
            return;

        for (int i = 0; i < huesos.Length; i++)
            entrada[i] = new Pose(huesos[i].localPosition, huesos[i].localRotation);

        animadorEstabaActivo = animador != null && animador.enabled;
        if (animadorEstabaActivo)
            animador.enabled = false;
    }

    public void PrepararBajada()
    {
        if (PuedePosar)
            System.Array.Copy(reposo, entrada, huesos.Length);
    }

    public bool EsPieIzquierdo(float lado)
    {
        return PuedePosar ? lado * piernaIzquierda.Lado > 0f : lado < 0f;
    }

    public void Aplicar(Transform tabla, float peso, float apoyoIzquierdo, float apoyoDerecho,
        float inclinacion, float balanceo)
    {
        if (!PuedePosar)
            return;

        for (int i = 0; i < huesos.Length; i++)
        {
            huesos[i].localPosition = Vector3.Lerp(entrada[i].position, reposo[i].position, peso);
            huesos[i].localRotation = Quaternion.Slerp(entrada[i].rotation, reposo[i].rotation, peso);
        }

        columna.rotation = Quaternion.AngleAxis(balanceo * peso, tabla.forward)
            * Quaternion.AngleAxis(inclinacion * peso, tabla.right) * columna.rotation;

        float agarre = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 1f, peso));
        bool manosInvertidas = MiranALadosOpuestos(tabla, manoIzquierda, manoDerecha,
            brazoIzquierdo, brazoDerecho);
        brazoIzquierdo.Agarrar(manosInvertidas ? manoDerecha : manoIzquierda, tabla, agarre);
        brazoDerecho.Agarrar(manosInvertidas ? manoIzquierda : manoDerecha, tabla, agarre);

        bool piesInvertidos = MiranALadosOpuestos(tabla, pieIzquierdo, pieDerecho,
            piernaIzquierda, piernaDerecha);
        float alturaTobillo = 0.16f * rem.lossyScale.y;
        piernaIzquierda.Apoyar(piesInvertidos ? pieDerecho : pieIzquierdo, tabla,
            apoyoIzquierdo, alturaTobillo);
        piernaDerecha.Apoyar(piesInvertidos ? pieIzquierdo : pieDerecho, tabla,
            apoyoDerecho, alturaTobillo);
    }

    private static bool MiranALadosOpuestos(Transform tabla, Transform izquierda, Transform derecha,
        Extremidad primera, Extremidad segunda)
    {
        float ladoMarcadores = Vector3.Dot(izquierda.position - derecha.position, tabla.right);
        return ladoMarcadores * (primera.Lado - segunda.Lado) < 0f;
    }

    public void DevolverControl()
    {
        if (!PuedePosar)
            return;

        for (int i = 0; i < huesos.Length; i++)
        {
            huesos[i].localPosition = reposo[i].position;
            huesos[i].localRotation = reposo[i].rotation;
        }

        if (animadorEstabaActivo && animador != null)
            animador.enabled = true;
    }

    private sealed class Extremidad
    {
        private readonly Transform inicio;
        private readonly Transform medio;
        private readonly Transform punta;
        private readonly Quaternion orientacionRelativaPunta;

        public bool Valida => inicio != null && medio != null && punta != null;
        public float Lado { get; }

        public Extremidad(Transform[] rig, string inicio, string medio, string punta, Transform rem)
        {
            this.inicio = ScooterConduccion.BuscarPieza(rig, inicio);
            this.medio = ScooterConduccion.BuscarPieza(rig, medio);
            this.punta = ScooterConduccion.BuscarPieza(rig, punta);
            if (!Valida)
                return;

            orientacionRelativaPunta = Quaternion.Inverse(rem.rotation) * this.punta.rotation;
            Lado = Mathf.Sign(Vector3.Dot(this.inicio.position - rem.position, rem.right));
        }

        public void Agarrar(Transform objetivo, Transform tabla, float peso)
        {
            Vector3 muneca = objetivo.position - 0.055f * tabla.forward - 0.026f * tabla.up;
            Alcanzar(muneca, -tabla.up + 0.32f * Lado * tabla.right, peso);
        }

        public void Apoyar(Transform objetivo, Transform tabla, float peso, float alturaTobillo)
        {
            float arco = 0.15f * Mathf.Sin(Mathf.PI * peso);
            Vector3 tobillo = objetivo.position + (alturaTobillo + arco) * tabla.up;
            Alcanzar(tobillo, tabla.forward + 0.20f * Lado * tabla.right, peso);
            punta.rotation = Quaternion.Slerp(punta.rotation,
                tabla.rotation * orientacionRelativaPunta, peso);
        }

        private void Alcanzar(Vector3 objetivo, Vector3 polo, float peso)
        {
            if (peso <= 0f)
                return;

            Vector3 origen = inicio.position;
            float superior = Vector3.Distance(origen, medio.position);
            float inferior = Vector3.Distance(medio.position, punta.position);
            Vector3 alcance = objetivo - origen;
            if (alcance.sqrMagnitude < 0.000001f || superior < 0.002f || inferior < 0.002f)
                return;

            Vector3 direccion = alcance.normalized;
            Vector3 flexion = Vector3.ProjectOnPlane(polo, direccion);
            if (flexion.sqrMagnitude < 0.000001f)
                flexion = Vector3.ProjectOnPlane(medio.position - origen, direccion);
            if (flexion.sqrMagnitude < 0.000001f)
                flexion = Vector3.ProjectOnPlane(inicio.right, direccion);

            float distancia = Mathf.Clamp(alcance.magnitude,
                Mathf.Abs(superior - inferior) + 0.001f, superior + inferior - 0.001f);
            float recorrido = (superior * superior - inferior * inferior + distancia * distancia)
                / (2f * distancia);
            float altura = Mathf.Sqrt(Mathf.Max(0f, superior * superior - recorrido * recorrido));
            Vector3 bisagra = origen + direccion * recorrido + flexion.normalized * altura;
            Vector3 extremo = origen + direccion * distancia;

            Quaternion rotacionInicio = inicio.localRotation;
            Quaternion rotacionMedio = medio.localRotation;
            inicio.rotation = Quaternion.FromToRotation(medio.position - origen, bisagra - origen)
                * inicio.rotation;
            medio.rotation = Quaternion.FromToRotation(punta.position - medio.position,
                extremo - medio.position) * medio.rotation;

            inicio.localRotation = Quaternion.Slerp(rotacionInicio, inicio.localRotation, peso);
            medio.localRotation = Quaternion.Slerp(rotacionMedio, medio.localRotation, peso);
        }
    }
}
