using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class SyncIndObject : MonoBehaviour
{
    public TMPro.TextMeshPro plainRef;
    public TMPro.TextMeshPro msRef;
    public string plainText;
    public float msText;
    public Color textColor;
    
    void Awake()
    {
        Destroy(gameObject, 1f);
    }

    // Update is called once per frame
    void Update()
    {
        plainRef.text = plainText;
        msRef.text = Math.Round(msText, MidpointRounding.AwayFromZero).ToString() + " ms";

        plainRef.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a - 30 * Time.deltaTime);
        msRef.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a - 30 * Time.deltaTime);
    }
}
