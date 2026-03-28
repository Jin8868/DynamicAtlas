using System.Collections;
using System.Collections.Generic;
using UI.Core.DynamicAtlas;
using UnityEngine;
using UnityEngine.UI;

public class DynamicAtlasTest : MonoBehaviour
{
    public DynamicRawImage image1;

    public DynamicRawImage image2;
    

    // Start is called before the first frame update
    void Start()
    {
        image1.SetSprite("28812");

        image2.SetSprite("Dialog");
    }

   
}