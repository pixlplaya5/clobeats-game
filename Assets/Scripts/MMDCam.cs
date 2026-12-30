using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Main camera used for MMD-style motion.
/// gameObject position/rotation is used as usual, adds distance parameter as camera zoom
/// </summary>
public class MMDCam : MonoBehaviour
{
    public static MMDCam Instance;
    public GameObject targetCamera;
    [SerializeField] Volume effectsVolume;
    Camera cam;
    public float distance = 0f; // z distance (zoom)
    public Color backColor = Color.white;
    public float fpsLimit = 60f;
    float elapsedTimeForFps = 0f;

    public bool freeFly = false;
    public float speed = 50f;
    public float lookSensitivity = 2f;
    public float damping = 5f;
    Vector3 velocity;

    void Start()
    {
        Instance = this;
        cam = targetCamera.GetComponent<Camera>();
    }

    void Update()
    {
        targetCamera.transform.position = new Vector3(
        targetCamera.transform.position.x,
        targetCamera.transform.position.y,
        -distance);

        cam.backgroundColor =
        new Color(backColor.r, backColor.g, backColor.b);

        // Framerate limiter
        if (fpsLimit > 0)
        {
            cam.enabled = false;
            elapsedTimeForFps += Time.deltaTime;
            if (elapsedTimeForFps > 1 / fpsLimit)
            {
                elapsedTimeForFps = 0;
                cam.enabled = true;
            }
            else
            {
                cam.enabled = false;
            }
        }
        else
        {
            cam.enabled = true;
        }

        // Free-fly mode
        if (freeFly)
        {
            // Mouse look
            float mx = Input.GetAxis("mouse_axis_0") * lookSensitivity;
            float my = -Input.GetAxis("mouse_axis_1") * lookSensitivity;
            transform.Rotate(0, mx, 0);
            transform.Rotate(my, 0, 0);

            // Movement
            Vector3 input = new Vector3(
                Input.GetAxis("Debug Horizontal"),
                Input.GetKey(KeyCode.Space) ? 1 : Input.GetKey(KeyCode.LeftControl) ? -1 : 0,
                Input.GetAxis("Debug Vertical")
            );
            if (Input.GetKey(KeyCode.LeftShift)) input *= 4f;
            velocity += transform.TransformVector(input.normalized) * speed * Time.deltaTime;
            velocity = Vector3.Lerp(velocity, Vector3.zero, damping * Time.deltaTime);
            transform.position += velocity * Time.deltaTime;
        }
    }

    public void SetEffect(string effKey, bool enabled, float strength)
    {
        if (effectsVolume == null && targetCamera != null)
        {
            effectsVolume = targetCamera.GetComponent<Volume>();
            if (effectsVolume == null)
            {
                effectsVolume = targetCamera.GetComponentInChildren<Volume>();
            }
        }

        if (effectsVolume == null)
        {
            Debug.LogError("[MMDCam.SetEffect] Assign a URP Volume to the camera's Effects Volume field.");
            return;
        }

        VolumeProfile profile = effectsVolume.profile;
        if (effKey == "static" || effKey == "tvstatic")
        {
            if (!profile.TryGet(out TVStaticVolume staticEffect))
            {
                staticEffect = profile.Add<TVStaticVolume>(true);
            }

            staticEffect.intensity.overrideState = enabled;
            staticEffect.intensity.value = strength;
            staticEffect.scanlineStrength.overrideState = enabled;
            staticEffect.scanlineStrength.value = strength;
        }
        else if (effKey == "bloom")
        {
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.intensity.overrideState = enabled;
            bloom.intensity.value = strength;

            fpsLimit = enabled ? Mathf.RoundToInt(60f - (45f * strength)) : 0;
        }
        else if (effKey == "dof")
        {
            if (!profile.TryGet(out DepthOfField dof))
            {
                dof = profile.Add<DepthOfField>(true);
            }
            dof.mode.overrideState = enabled;
            dof.mode.value = DepthOfFieldMode.Bokeh;
            dof.focusDistance.overrideState = enabled;
            dof.focusDistance.value = strength;
        }
        else
        {
            Debug.LogWarning($"[MMDCam.SetEffect] Unsupported effect '{effKey}'.");
            return;
        }
    }

    public void PlayAnimBuiltin(string anim)
    {
        Animator targAnim = GetComponent<Animator>();
        if (targAnim)
        {
            targAnim.Play(anim);
        }
    }

    // these are for convenience if we're using singleton references
    public Vector3 GetPosition()
    {
        return transform.position;
    }

    public void SetPosition(Vector3 pos)
    {
        transform.position = new Vector3(pos.x, pos.y, pos.z); // ensures no conflicts
    }

    public Quaternion GetRotation()
    {
        return transform.rotation;
    }

    public void SetRotation(Vector3 rot)
    {
        transform.rotation = Quaternion.Euler(rot.x, rot.y, rot.z);
    }
    public float GetDistance()
    {
        return distance;
    }
    public void SetDistance(float dis)
    {
        distance = dis;
    }

    public bool GetVisibility()
    {
        return gameObject.activeSelf;
    }
    public void SetVisibility(bool toggle)
    {
        gameObject.SetActive(toggle);
    }
}
