using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Core.DynamicAtlas
{
    [RequireComponent(typeof(RawImage))]
    public class DynamicRawImage : MonoBehaviour
    {
        public string imagePath;
        
        private RawImage m_rawImage;
        
        private string m_imageName;
        
        private void Awake()
        {
            m_rawImage = GetComponent<RawImage>();
        }

        private void OnDestroy()
        {
            ReleaseTexture();
        }

        private void ReleaseTexture()
        {
            if (m_rawImage == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(m_imageName))
            {
                return;
            }
            
            m_rawImage.texture = null;
            string fullPath = GetTextureFullPath(m_imageName);
            DynamicAtlasManager.Instance.ReleaseTexture(fullPath);
        }

        public string GetTextureFullPath(string imageName)
        {
            string fullPath = string.Format(imagePath, imageName);
            return fullPath;
        }
        
        public void SetSprite(string imageName)
        {
            if (m_rawImage == null)
            {
                return;
            }
            
            if (string.IsNullOrEmpty(imagePath))
            {
                return;
            }

            if (string.IsNullOrEmpty(imageName))
            {
                return;
            }

            // 如果之前的名字不为空，说明赋值过，需要先释放之前的资源
            if (!string.IsNullOrEmpty(m_imageName))
            {
                ReleaseTexture();
            }
            m_imageName =  imageName;
            
            string fullPath = GetTextureFullPath(imageName);
            var rectInfo = DynamicAtlasManager.Instance.GetTexture(fullPath);
            if (rectInfo == null)
            {
                Debug.Log($"[DynamicRawImage]:SetTexture rectInfo is null");
                return;
            }

            m_rawImage.texture = rectInfo.mainTexture;
            float posX = 1.0f * rectInfo.rect.x / rectInfo.mainTexture.width;
            float posY = 1.0f * rectInfo.rect.y / rectInfo.mainTexture.height;
            float width = 1.0f * rectInfo.rect.width / rectInfo.mainTexture.width;
            float height = 1.0f * rectInfo.rect.height / rectInfo.mainTexture.height;
            m_rawImage.uvRect = new Rect(posX, posY, width, height);
        }
    }
}