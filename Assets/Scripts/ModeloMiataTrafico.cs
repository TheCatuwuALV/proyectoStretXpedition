using System;
using System.IO;
using UnityEngine;

public sealed class ModeloMiataTrafico : ScriptableObject
{
    private const uint Firma = 0x314D5853; // SXM1
    private static readonly string[] Nombres =
    {
        "Carrocería", "Parabrisas", "Rueda delantera izquierda", "Rueda delantera derecha",
        "Rueda trasera izquierda", "Rueda trasera derecha", "Faro izquierdo", "Faro derecho"
    };

    [SerializeField] private TextAsset geometria;
    [SerializeField] private Material paleta;
    [SerializeField] private Material cristal;

    internal readonly struct Pieza
    {
        internal readonly Mesh Malla;
        private readonly Vector3 pivote;
        private readonly Material material;

        internal Pieza(Mesh malla, Vector3 pivote, Material material)
        {
            Malla = malla;
            this.pivote = pivote;
            this.material = material;
        }

        internal Transform Montar(Transform padre)
        {
            var objeto = new GameObject(Malla.name);
            objeto.transform.SetParent(padre, false);
            objeto.transform.localPosition = pivote;
            objeto.AddComponent<MeshFilter>().sharedMesh = Malla;
            var renderer = objeto.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.allowOcclusionWhenDynamic = false;
            return objeto.transform;
        }
    }

    internal static Pieza[] Cargar()
    {
        var datos = Resources.Load<ModeloMiataTrafico>("Trafico/ModeloMiata");
        if (datos == null || datos.geometria == null || datos.paleta == null || datos.cristal == null)
        {
            Debug.LogError("Faltan las mallas o los materiales de ModeloMiata en Resources/Trafico.");
            return null;
        }

        var piezas = new Pieza[Nombres.Length];
        try
        {
            // El archivo contiene vértices locales y pivotes en metros, con Y arriba y +Z al frente.
            using (var lector = new BinaryReader(new MemoryStream(datos.geometria.bytes, false)))
            {
                if (lector.ReadUInt32() != Firma || lector.ReadByte() != piezas.Length)
                    throw new InvalidDataException("El Miata necesita ocho mallas.");

                for (int i = 0; i < piezas.Length; i++)
                    piezas[i] = LeerPieza(lector, Nombres[i], i == 1 ? datos.cristal : datos.paleta);
                if (lector.BaseStream.Position != lector.BaseStream.Length)
                    throw new InvalidDataException("Sobran datos después de la última malla.");
            }
            return piezas;
        }
        catch (Exception error) when (error is InvalidDataException || error is EndOfStreamException)
        {
            Liberar(piezas);
            Debug.LogError("No se pudo cargar el Miata completo. " + error.Message);
            return null;
        }
    }

    private static Pieza LeerPieza(BinaryReader lector, string nombre, Material material)
    {
        Vector3 pivote = LeerVector(lector);
        int cantidadVertices = lector.ReadUInt16();
        int cantidadIndices = lector.ReadInt32();
        long disponibles = lector.BaseStream.Length - lector.BaseStream.Position;
        if (cantidadVertices < 3 || cantidadIndices < 3 || cantidadIndices % 3 != 0
            || 32L * cantidadVertices + 2L * cantidadIndices > disponibles)
            throw new InvalidDataException("Malla incompleta: " + nombre);

        var vertices = new Vector3[cantidadVertices];
        var normales = new Vector3[cantidadVertices];
        var uv = new Vector2[cantidadVertices];
        for (int i = 0; i < cantidadVertices; i++)
        {
            vertices[i] = LeerVector(lector);
            normales[i] = LeerVector(lector);
            uv[i] = new Vector2(lector.ReadSingle(), lector.ReadSingle());
        }

        var triangulos = new int[cantidadIndices];
        for (int i = 0; i < cantidadIndices; i++)
        {
            int indice = lector.ReadUInt16();
            if (indice >= cantidadVertices)
                throw new InvalidDataException("Índice de triángulo inválido: " + nombre);
            triangulos[i] = indice;
        }

        var malla = new Mesh
        {
            name = nombre,
            vertices = vertices,
            normals = normales,
            uv = uv,
            triangles = triangulos
        };
        malla.UploadMeshData(true);
        return new Pieza(malla, pivote, material);
    }

    private static Vector3 LeerVector(BinaryReader lector)
    {
        return new Vector3(lector.ReadSingle(), lector.ReadSingle(), lector.ReadSingle());
    }

    internal static void Liberar(Pieza[] piezas)
    {
        if (piezas == null)
            return;
        foreach (var pieza in piezas)
        {
            if (pieza.Malla != null)
                Destroy(pieza.Malla);
        }
    }
}
