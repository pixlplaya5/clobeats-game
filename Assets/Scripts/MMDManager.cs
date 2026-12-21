using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MMDManager : MonoBehaviour
{
    public static MMDManager Instance;
    public Light worldLight;
    // Start is called before the first frame update
    void Start()
    {
        Instance = this;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
