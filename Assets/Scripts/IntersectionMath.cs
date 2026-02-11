using UnityEngine;
using System.Collections.Generic;

public static class IntersectionMath
{
    // Intersection with triangle
    public static float IntersectTriangle(Vector3 origin, Vector3 dir, WorldTriangle tri)
    {
        const float EPSILON = 0.0000001f;
        Vector3 edge1 = tri.v1 - tri.v0;
        Vector3 edge2 = tri.v2 - tri.v0;
        Vector3 h = Vector3.Cross(dir, edge2);
        float a = Vector3.Dot(edge1, h);

        if (a > -EPSILON && a < EPSILON) return -1f;

        float f = 1.0f / a;
        Vector3 s = origin - tri.v0;
        float u = f * Vector3.Dot(s, h);
        if (u < 0.0f || u > 1.0f) return -1f;

        Vector3 q = Vector3.Cross(s, edge1);
        float v = f * Vector3.Dot(dir, q);
        if (v < 0.0f || u + v > 1.0f) return -1f;

        float t = f * Vector3.Dot(edge2, q);
        return (t > EPSILON) ? t : -1f;
    }

    // P(t) = Origin + Dir*t + 0.5*Acc*t^2
    public static float IntersectTriangleParabolic(Vector3 origin, Vector3 dir, Vector3 acc, WorldTriangle tri)
    {
        const float EPSILON = 1e-7f;
        
        // Calculate Plane Normal
        Vector3 edge1 = tri.v1 - tri.v0;
        Vector3 edge2 = tri.v2 - tri.v0;
        Vector3 N = Vector3.Cross(edge1, edge2); 

        // Quadratic Coefficients: A*t^2 + B*t + C = 0
        // Derived from: Dot(N, (Origin + Dir*t + 0.5*Acc*t^2) - v0) = 0
        float A = 0.5f * Vector3.Dot(N, acc);
        float B = Vector3.Dot(N, dir);
        float C = Vector3.Dot(N, origin - tri.v0);

        // Solve Quadratic Equation
        // If A is zero, the ray is straight (Linear)
        if (Mathf.Abs(A) < EPSILON)
        {
            if (Mathf.Abs(B) < EPSILON) return -1f; // Parallel to plane
            float tLin = -C / B;
            if (tLin < EPSILON) return -1f; // Behind camera
            
            // Check if linear hit is inside triangle
            return CheckBarycentric(origin + dir * tLin, tri) ? tLin : -1f;
        }

        float discriminant = B * B - 4 * A * C;
        if (discriminant < 0) return -1f; // Ray misses the plane entirely 

        float sqrtDisc = Mathf.Sqrt(discriminant);
        float t1 = (-B - sqrtDisc) / (2 * A);
        float t2 = (-B + sqrtDisc) / (2 * A);

        float t = -1f;
        if (t1 > EPSILON) t = t1;
        if (t2 > EPSILON && (t < 0 || t2 < t)) t = t2;

        if (t < 0) return -1f;

        // We must calculate the curved hit position
        Vector3 hitPos = origin + dir * t + 0.5f * acc * t * t;
        
        if (CheckBarycentric(hitPos, tri)) return t;

        return -1f;
    }

    private static bool CheckBarycentric(Vector3 p, WorldTriangle tri)
    {
        Vector3 edge1 = tri.v1 - tri.v0;
        Vector3 edge2 = tri.v2 - tri.v0;
        Vector3 h = p - tri.v0;

        float d00 = Vector3.Dot(edge1, edge1);
        float d01 = Vector3.Dot(edge1, edge2);
        float d11 = Vector3.Dot(edge2, edge2);
        float d20 = Vector3.Dot(h, edge1);
        float d21 = Vector3.Dot(h, edge2);

        float denom = d00 * d11 - d01 * d01;
        if (Mathf.Abs(denom) < 1e-8f) return false;

        float v = (d11 * d20 - d01 * d21) / denom;
        float w = (d00 * d21 - d01 * d20) / denom;
        float u = 1.0f - v - w;

        return (v >= 0) && (w >= 0) && (u >= 0);
    }

    // LIGHTING 
    public static Color CalculateLighting(Vector3 hitPoint, Vector3 normal, List<RayLight> lights, List<TracingObject> sceneObjects, bool enableShadows)
    {
        Color finalColor = Color.black;
        Color ambient = new Color(0.1f, 0.1f, 0.1f);
        finalColor += ambient;

        foreach (var light in lights)
        {
            Vector3 lightDir;
            float dist;
            
            if (light.type == LightType.Directional) {
                lightDir = -light.direction;
                dist = float.MaxValue;
            } else {
                Vector3 toLight = light.position - hitPoint;
                dist = toLight.magnitude;
                lightDir = toLight.normalized;
            }

            float diff = Mathf.Max(0f, Vector3.Dot(normal, lightDir));
            if (diff <= 0) continue;

            if (enableShadows)
            {
                // Simple linear shadow check (ignores black hole curvature for shadows for performance/simplicity)
                if (IsShadowed(hitPoint, lightDir, dist, sceneObjects)) continue;
            }

            finalColor += light.color * light.intensity * diff;
        }
        return finalColor;
    }

    private static bool IsShadowed(Vector3 origin, Vector3 dir, float maxDist, List<TracingObject> objects)
    {
        UnityEngine.Ray ray = new UnityEngine.Ray(origin + dir * 0.01f, dir);
        foreach (var obj in objects)
        {
            if (!obj.bounds.IntersectRay(ray)) continue;
            foreach (var tri in obj.triangles)
            {
                float t = IntersectTriangle(ray.origin, ray.direction, tri);
                if (t > 0 && t < maxDist) return true;
            }
        }
        return false;
    }
}