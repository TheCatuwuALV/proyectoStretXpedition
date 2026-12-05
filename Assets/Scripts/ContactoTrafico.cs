using UnityEngine;

public sealed class ContactoTrafico : MonoBehaviour
{
    internal TraficoDistrito Trafico { get; set; }

    private void OnControllerColliderHit(ControllerColliderHit contacto)
    {
        if (Trafico != null)
            Trafico.ChoqueDelJugador(contacto.controller, contacto.collider);
    }
}
