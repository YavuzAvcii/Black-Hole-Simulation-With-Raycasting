using UnityEngine;
using System.Collections.Generic;
using System.Threading.Tasks;

public class RayTracer : MonoBehaviour
{
    [Header("Settings")]
    public int width = 640;
    public int height = 480;
    public List<GameObject> sceneObjects = new List<GameObject>();
    
    [Header("Features")]
    public bool enableShadows = true;
    
    [Header("Black Hole Settings")]
    public bool enableBlackHole = false;
    public Vector3 blackHolePosition = Vector3.zero;
    [Range(-20, 20)] public float blackHoleGravity = 0.0f;

    // INTERNAL STATE
    private Texture2D _targetTexture;
    private Color[] _frameBuffer;
    private bool _isReady = false;
    
    // The separate Data Handler
    private SceneData _sceneData = new SceneData();

    void Start()
    {
        _targetTexture = new Texture2D(width, height, TextureFormat.RGB24, false);
        _frameBuffer = new Color[width * height];
        
        // Initial build
        _sceneData.BuildScene(sceneObjects);
        _sceneData.BuildLights();
        
        // Paint black
        for (int i = 0; i < _frameBuffer.Length; i++) _frameBuffer[i] = Color.black;
        _targetTexture.SetPixels(_frameBuffer);
        _targetTexture.Apply();

        _isReady = true;
        Debug.Log("Ray Tracer Ready (Modular). Press SPACE to render.");
    }

    void Update()
    {
        // Render when space key pressed
        if (_isReady && Input.GetKeyDown(KeyCode.Space))
        {
            // Sync Unity Transforms & Rebuild Data
            Physics.SyncTransforms();
            _sceneData.BuildScene(sceneObjects);
            _sceneData.BuildLights();
            
            Debug.Log("Rendering...");
            RenderFrame();
        }
    }

    void RenderFrame()
    {
        // Capture Camera Data (Main Thread)
        Camera cam = GetComponent<Camera>();
        Vector3 camPos = transform.position;
        Matrix4x4 camLocalToWorld = transform.localToWorldMatrix;
        
        float fovRad = cam.fieldOfView * Mathf.Deg2Rad;
        float scale = Mathf.Tan(fovRad * 0.5f);
        float aspectRatio = (float)width / (float)height;

        // Parallel Rendering Loop
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                // Generate Ray 
                float px = (2 * (x + 0.5f) / (float)width - 1) * aspectRatio * scale;
                float py = (2 * (y + 0.5f) / (float)height - 1) * scale;
                Vector3 localDir = new Vector3(px, py, 1).normalized;
                Vector3 dir = camLocalToWorld.MultiplyVector(localDir).normalized;

                // Trace
                Color pixelColor = TraceRay(camPos, dir);
                _frameBuffer[y * width + x] = pixelColor;
            }
        });

        // Update Texture
        _targetTexture.SetPixels(_frameBuffer);
        _targetTexture.Apply();
        Debug.Log("Done!");
    }

    Color TraceRay(Vector3 origin, Vector3 direction)
    {
        float closestT = float.MaxValue;
        WorldTriangle? closestHit = null;
        UnityEngine.Ray ray = new UnityEngine.Ray(origin, direction);

        // Calculate Gravity (Per-Ray)
        Vector3 acceleration = Vector3.zero;
        if (enableBlackHole)
        {
            // Vector from Ray Origin to Black Hole
            Vector3 originToHole = blackHolePosition - origin;
            
            // 2. Project that vector onto the Ray Direction to find the "Closest Approach"
            // (This tells us where the ray passes the black hole)
            float tClosest = Vector3.Dot(originToHole, direction);
            Vector3 closestPointOnLine = origin + direction * tClosest;
            
            // Calculate Pull Direction: From the Ray -> Towards the Hole
            Vector3 pullVector = blackHolePosition - closestPointOnLine;
            
            // If ray goes straight through the center, pull is zero
            if (pullVector.sqrMagnitude > 0.0001f)
            {
                acceleration = pullVector.normalized * blackHoleGravity;
            }
        }

        foreach (var obj in _sceneData.Objects)
        {
            // Optimization: Box Check 
            // (Note: We still use the linear box check for speed. 
            // Extreme curves might miss the box but hit the object, but this is acceptable for homework)
            if (!enableBlackHole)
            {
                if (!obj.bounds.IntersectRay(ray)) continue;
            }

            foreach (var tri in obj.triangles)
            {
                float t;

                // Switch Logic
                if (enableBlackHole && acceleration != Vector3.zero)
                {
                    // Use NEW Parabolic Math
                    t = IntersectionMath.IntersectTriangleParabolic(origin, direction, acceleration, tri);
                }
                else
                {
                    // Use OLD Linear Math
                    t = IntersectionMath.IntersectTriangle(origin, direction, tri);
                }

                if (t > 0 && t < closestT)
                {
                    closestT = t;
                    closestHit = tri;
                }
            }
        }

        // STEP 3C: Calculate Curved Hit Point for Lighting
        if (closestHit.HasValue)
        {
            Vector3 hitPoint;
            
            if (enableBlackHole)
                // P(t) = O + vt + 0.5at^2
                hitPoint = origin + direction * closestT + 0.5f * acceleration * closestT * closestT;
            else
                // P(t) = O + vt
                hitPoint = origin + direction * closestT;

            return IntersectionMath.CalculateLighting(
                hitPoint, 
                closestHit.Value.normal, 
                _sceneData.Lights, 
                _sceneData.Objects, 
                enableShadows
            );
        }

        return Color.black;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (_targetTexture != null) Graphics.Blit(_targetTexture, destination);
    }
}