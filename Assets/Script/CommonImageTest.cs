using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CommonImageTest : MonoBehaviour
{
    
    public RawImage image1;

    public RawImage image2;

    private const string ICON_PATH = "Icon/{0}";
    private const string IMAGE_PATH = "Image/{0}";
    // Start is called before the first frame update
    void Start()
    {
        image1.texture = Resources.Load<Texture>(string.Format(ICON_PATH, 28812));
        image2.texture = Resources.Load<Texture>(string.Format(IMAGE_PATH, "Dialog"));
    }

   
}
