using System.Collections;
using System.Collections.Generic;
using UI.Core.DynamicAtlas;
using UnityEngine;
using UnityEngine.UI;

public class DynamicAtlasTest : MonoBehaviour
{
    public DynamicRawImage image1;

    public DynamicRawImage image2;
    
    
    public DynamicRawImage image3;

    public DynamicRawImage image4;
    
    public DynamicRawImage image5;

    public DynamicRawImage image6;
    // Start is called before the first frame update
    void Start()
    {
        image1.SetSprite("28812");

        image2.SetSprite("Dialog");
        
        image3.SetSprite("28904");
        
        image4.SetSprite("28909");
        
        image5.SetSprite("Dialog2");
        
        image6.SetSprite("Dialog3");
    }

   
}