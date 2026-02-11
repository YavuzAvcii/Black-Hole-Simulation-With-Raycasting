using UnityEngine;
using System.Collections.Generic;

// DATA STRUCTURES
public struct WorldTriangle
{
    public Vector3 v0, v1, v2;
    public Vector3 normal;
}

public struct RayLight
{
    public LightType type;
    public Vector3 position;
    public Vector3 direction;
    public Color color;
    public float intensity;
}

public class TracingObject
{
    public Bounds bounds;
    public List<WorldTriangle> triangles = new List<WorldTriangle>();
}

// SCENE MANAGER 
public class SceneData
{
    public List<TracingObject> Objects = new List<TracingObject>();
    public List<RayLight> Lights = new List<RayLight>();

    // Parses Unity GameObjects into our TracingObjects
    public void BuildScene(List<GameObject> unityObjects)
    {
        Objects.Clear();
        int totalTris = 0;

        foreach (GameObject obj in unityObjects)
        {
            if (obj == null) continue;
            MeshFilter mf = obj.GetComponent<MeshFilter>();
            if (mf == null) continue;

            // Create Data Container
            TracingObject tobj = new TracingObject();
            Renderer rend = obj.GetComponent<Renderer>();
            if (rend != null) tobj.bounds = rend.bounds;

            // Extract Mesh Data
            Mesh mesh = mf.sharedMesh;
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Matrix4x4 localToWorld = obj.transform.localToWorldMatrix;

            // Transform to World Space
            for (int i = 0; i < tris.Length; i += 3)
            {
                WorldTriangle t = new WorldTriangle();
                t.v0 = localToWorld.MultiplyPoint3x4(verts[tris[i]]);
                t.v1 = localToWorld.MultiplyPoint3x4(verts[tris[i+1]]);
                t.v2 = localToWorld.MultiplyPoint3x4(verts[tris[i+2]]);
                
                // Calculate Geometric Normal
                Vector3 edge1 = t.v1 - t.v0;
                Vector3 edge2 = t.v2 - t.v0;
                t.normal = Vector3.Cross(edge1, edge2).normalized;

                tobj.triangles.Add(t);
            }
            Objects.Add(tobj);
            totalTris += tris.Length / 3;
        }
        Debug.Log($"Scene Built. Objects: {Objects.Count}, Triangles: {totalTris}");
    }

    // Parses Unity Lights into Thread-Safe RayLights
    public void BuildLights()
    {
        Lights.Clear();
        Light[] unityLights = GameObject.FindObjectsOfType<Light>();

        foreach (Light l in unityLights)
        {
            RayLight rl = new RayLight
            {
                type = l.type,
                color = l.color,
                intensity = l.intensity,
                position = l.transform.position,
                direction = l.transform.forward
            };
            Lights.Add(rl);
        }
        Debug.Log($"Lights Baked: {Lights.Count}");
    }
}