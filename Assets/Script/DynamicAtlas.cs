using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace UI.Core.DynamicAtlas
{
    public class TextureRectRefInfo
    {
        public IntRect rect;
        public int refCount;

        public TextureRectRefInfo(IntRect rect, int refCount)
        {
            this.rect = rect;
            this.refCount = refCount;
        }
    }

    public class TextureRectInfo
    {
        public IntRect rect;
        public Texture mainTexture;

        public TextureRectInfo(IntRect rect, Texture mainTexture)
        {
            this.rect = rect;
            this.mainTexture = mainTexture;
        }
    }
    
    public class DynamicAtlas : IDisposable
    {
        private const string LOG_TAG = "[DynamicAtlas]:";
        private const int DEFAULT_WIDTH = 512;
        private const int DEFAULT_HEIGHT = 512;
        private const int PADDING = 2;

        private RenderTexture m_MainTexture;
        private SimpleMaxRect m_textureRect;

        private Dictionary<string, TextureRectRefInfo> m_texutreRefCountDic =
            new Dictionary<string, TextureRectRefInfo>();

        private delegate TextureRectInfo LoadTextureCallback(string path, Texture2D texture);

        public bool IsEmpty => m_texutreRefCountDic.Count == 0;

        public DynamicAtlas()
        {
            m_MainTexture = new RenderTexture(DEFAULT_WIDTH, DEFAULT_HEIGHT, 0, RenderTextureFormat.ARGB32);
            m_MainTexture.Create();
            m_textureRect = new SimpleMaxRect(DEFAULT_WIDTH, DEFAULT_HEIGHT);
            m_texutreRefCountDic = new Dictionary<string, TextureRectRefInfo>();
        }


        /// <summary>
        /// 通过路径获取贴图
        /// </summary>
        /// <param name="texturePath">贴图路径</param>
        /// <returns></returns>
        public TextureRectInfo GetTexture(string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
            {
                Debug.Log($"{LOG_TAG}:texturePath is null or empty!");
                return null;
            }

            //如果已经有缓存则缓存
            if (m_texutreRefCountDic.TryGetValue(texturePath, out TextureRectRefInfo info))
            {
                info.refCount++;
                // 缓存中存储的是含 padding 的完整 rect，返回去掉 padding 的内部区域
                IntRect innerRect = new IntRect(info.rect.x + PADDING, info.rect.y + PADDING,
                    info.rect.width - PADDING * 2, info.rect.height - PADDING * 2);
                TextureRectInfo rectInfo = new TextureRectInfo(innerRect, m_MainTexture);
                return rectInfo;
            }

            //不存在则加载并拷贝到住贴图中
            return LoadTexture(texturePath, SetTextureIntoRect);
        }

        /// <summary>
        /// 加载对应路径的贴图
        /// </summary>
        /// <param name="texturePath">贴图资源路径</param>
        /// <param name="loadCallBack">记载完成回调</param>
        /// <returns>贴图矩形信息</returns>
        private TextureRectInfo LoadTexture(string texturePath, LoadTextureCallback loadCallBack)
        {
            Texture2D texture = Resources.Load<Texture2D>(texturePath);
            return loadCallBack?.Invoke(texturePath, texture);
        }

        /// <summary>
        /// 设置加载路径的贴图
        /// </summary>
        /// <param name="texturePath">图片路径</param>
        /// <param name="texture">记载的贴图</param>
        /// <returns>贴图矩形信息</returns>
        private TextureRectInfo SetTextureIntoRect(string texturePath, Texture2D texture)
        {
            if (texture == null || m_MainTexture == null)
            {
                return null;
            }

            if (m_textureRect == null)
            {
                return null;
            }

            // 分配时包含 padding，避免 GPU 采样精度导致的边缘颜色混合
            IntRect newTextureRect = m_textureRect.Insert(texture.width + PADDING * 2, texture.height + PADDING * 2);
            //位置返回为空说明放不下了
            if (newTextureRect == null)
            {
                Debug.Log($"{LOG_TAG} textureRect is full");
                return null;
            }

            // 实际像素写入到 padding 内部区域
            IntRect innerRect = new IntRect(newTextureRect.x + PADDING, newTextureRect.y + PADDING,
                texture.width, texture.height);
            CopyIntoMainTexture(texture, innerRect);

            //添加缓存（存储含 padding 的完整 rect，用于后续回收）
            TextureRectRefInfo rectInfo = new TextureRectRefInfo(newTextureRect, 1);
            m_texutreRefCountDic.Add(texturePath, rectInfo);

            // 返回内部区域供 UV 采样使用
            TextureRectInfo rectRectInfo = new TextureRectInfo(innerRect, m_MainTexture);
            return rectRectInfo;
        }

        /// <summary>
        /// 拷贝贴图到主纹理中
        /// </summary>
        /// <param name="texture">新加载贴图</param>
        /// <param name="rect">贴图在纹理的位置</param>
        private void CopyIntoMainTexture(Texture2D texture, IntRect rect)
        {
            if (m_MainTexture == null)
            {
                Debug.Log($"{LOG_TAG}mainTexture is null!");
                return;
            }

            // 通过临时 RT 解压任意格式的源贴图，再拷贝到主 RT
            RenderTexture tempRT = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(texture, tempRT);
            Graphics.CopyTexture(tempRT, 0, 0, 0, 0, texture.width, texture.height, m_MainTexture, 0, 0, rect.x,
                rect.y);
            RenderTexture.ReleaseTemporary(tempRT);
        }

       /// <summary>
       /// 通过路径释放一张贴图
       /// </summary>
       /// <param name="texturePath">贴图路径</param>
       /// <returns>是否引用计数为0</returns>
        public bool ReleaseTexture(string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
            {
                return false;
            }

            bool isNonRef = false;
            if (m_texutreRefCountDic.TryGetValue(texturePath, out TextureRectRefInfo info))
            {
                info.refCount--;
                if (info.refCount <= 0)
                {
                    //清除颜色
                    ClearTextureRect(info.rect);
                    m_textureRect.Recycle(info.rect);
                    m_texutreRefCountDic.Remove(texturePath);
                    isNonRef = true;
                }
            }
            
            return  isNonRef;
        }

        /// <summary>
        /// 清空主纹理对应位置的图片
        /// </summary>
        /// <param name="rect">纹理矩形位置</param>
        private void ClearTextureRect(IntRect rect)
        {
            RenderTexture prev = RenderTexture.active;
            Graphics.SetRenderTarget(m_MainTexture);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, m_MainTexture.width, m_MainTexture.height, 0);
            GL.Viewport(new UnityEngine.Rect(rect.x, rect.y, rect.width, rect.height));
            GL.Clear(true, true, Color.clear);
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (m_MainTexture != null)
            {
                m_MainTexture.Release();
                UnityEngine.Object.Destroy(m_MainTexture);
                m_MainTexture = null;
            }

            if (m_textureRect != null)
            {
                m_textureRect.Dispose();
                m_textureRect = null;
            }
        }
    }
}