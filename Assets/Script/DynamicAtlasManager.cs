using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Core.DynamicAtlas
{
    public class DynamicAtlasManager : IDisposable
    {
        private const string LOG_TAG = "[DynamicAtlasManager]:";

        private List<DynamicAtlas> m_atlasList = new List<DynamicAtlas>();

        // 记录每个 path 属于哪张图集，用于 O(1) 查找
        private Dictionary<string, DynamicAtlas> m_pathToAtlas = new Dictionary<string, DynamicAtlas>();

        #region 单例模式

        private DynamicAtlasManager()
        {
            
        }
        
        private static DynamicAtlasManager m_instance;

        public static DynamicAtlasManager Instance
        {
            get
            {
                if (m_instance == null)
                {
                    m_instance = new DynamicAtlasManager();
                }

                return m_instance;
            }
        }

        #endregion

        /// <summary>
        /// 获取贴图，自动处理缓存命中和图集扩容
        /// </summary>
        public TextureRectInfo GetTexture(string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
            {
                Debug.Log($"{LOG_TAG} texturePath is null or empty!");
                return null;
            }

            // 已缓存：直接从所属图集获取（仅增加引用计数）
            if (m_pathToAtlas.TryGetValue(texturePath, out DynamicAtlas cachedAtlas))
            {
                return cachedAtlas.GetTexture(texturePath);
            }

            // 未缓存：依次尝试塞入现有图集
            foreach (var atlas in m_atlasList)
            {
                TextureRectInfo result = atlas.GetTexture(texturePath);
                if (result != null)
                {
                    m_pathToAtlas[texturePath] = atlas;
                    return result;
                }
            }

            // 所有图集已满：新建一张
            Debug.Log($"{LOG_TAG} all atlases full, creating a new one. total: {m_atlasList.Count + 1}");
            DynamicAtlas newAtlas = new DynamicAtlas();
            m_atlasList.Add(newAtlas);
            TextureRectInfo newResult = newAtlas.GetTexture(texturePath);
            if (newResult != null)
            {
                m_pathToAtlas[texturePath] = newAtlas;
            }
            return newResult;
        }
        

        /// <summary>
        /// 释放贴图引用，引用归零时回收图集空间；图集完全清空时销毁图集
        /// </summary>
        public void ReleaseTexture(string texturePath)
        {
            if (string.IsNullOrEmpty(texturePath))
                return;

            if (!m_pathToAtlas.TryGetValue(texturePath, out DynamicAtlas atlas))
                return;

            bool isNonRef =  atlas.ReleaseTexture(texturePath);
            // 如果引用技术为0，移除缓存
            if (isNonRef)
            {
                m_pathToAtlas.Remove(texturePath);
            }
            
            // 图集已空则销毁并移除
            if (atlas.IsEmpty)
            {
                m_atlasList.Remove(atlas);
                atlas.Dispose();
            }
        }

        /// <summary>
        /// 销毁所有图集
        /// </summary>
        public void Dispose()
        {
            foreach (var atlas in m_atlasList)
            {
                atlas.Dispose();
            }
            m_atlasList.Clear();
            m_pathToAtlas.Clear();
        }
    }
}