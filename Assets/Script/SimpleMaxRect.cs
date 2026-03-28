using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Core.DynamicAtlas
{
    /// <summary>
    /// 整数矩形，用于表示图集中的区域
    /// </summary>
    public class IntRect
    {
        public int x;
        public int y;
        public int width;
        public int height;

        public int right => x + width;
        public int top => y + height;
        public int size => width * height;

        public Rect rect => new Rect(x, y, width, height);

        public IntRect(int x, int y, int width, int height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }

        public override string ToString()
        {
            return string.Format("x:{0}_y:{1}_width:{2}_height:{3}_top:{4}_right:{5}", x, y, width, height, top, right);
        }
    }

    /// <summary>
    /// 简单的 MaxRect 矩形装箱算法，支持插入和回收
    /// </summary>
    public class SimpleMaxRect:IDisposable
    {
        private int m_width;
        private int m_height;
        private List<IntRect> m_freeRects = new List<IntRect>();

        public SimpleMaxRect(int width, int height)
        {
            m_width = width;
            m_height = height;
            m_freeRects.Add(new IntRect(0, 0, width, height));
        }

        /// <summary>
        /// 插入一个矩形，返回放置位置；失败返回 null
        /// </summary>
        public IntRect Insert(int w, int h)
        {
            // 1. 找最佳空闲区域（最短边匹配优先 BSSF）
            int bestIdx = -1;
            int bestShort = int.MaxValue;
            for (int i = 0; i < m_freeRects.Count; i++)
            {
                var free = m_freeRects[i];
                if (w <= free.width && h <= free.height)
                {
                    int leftover = Mathf.Min(free.width - w, free.height - h);
                    if (leftover < bestShort)
                    {
                        bestShort = leftover;
                        bestIdx = i;
                    }
                }
            }
            if (bestIdx < 0) return null;

            // 2. 放置
            var best = m_freeRects[bestIdx];
            var placed = new IntRect(best.x, best.y, w, h);

            // 3. 裁剪所有重叠的空闲矩形
            for (int i = m_freeRects.Count - 1; i >= 0; i--)
            {
                if (Overlaps(placed, m_freeRects[i]))
                {
                    SplitFreeRect(m_freeRects[i], placed);
                    m_freeRects.RemoveAt(i);
                }
            }

            // 4. 去除冗余
            RemoveRedundant();
            return placed;
        }

        /// <summary>
        /// 回收（释放）一个已放置的矩形区域，使其重新可用
        /// </summary>
        /// <param name="rect">之前 Insert 返回的矩形</param>
        public void Recycle(IntRect rect)
        {
            if (rect == null) return;

            // 1. 边界校验
            if (rect.x < 0 || rect.y < 0 || rect.right > m_width || rect.top > m_height)
                return;
            if (rect.width <= 0 || rect.height <= 0)
                return;

            // 2. 将释放区域加入空闲列表
            m_freeRects.Add(new IntRect(rect.x, rect.y, rect.width, rect.height));

            // 3. 合并空闲矩形
            MergeFreeRects();

            // 4. 去除冗余
            RemoveRedundant();
        }

        /// <summary>
        /// 重置，清空所有已分配区域
        /// </summary>
        public void Reset()
        {
            m_freeRects.Clear();
            m_freeRects.Add(new IntRect(0, 0, m_width, m_height));
        }

        /// <summary>
        /// 当前空闲矩形数量（可用于调试）
        /// </summary>
        public int FreeRectCount => m_freeRects.Count;

        private bool Overlaps(IntRect a, IntRect b)
        {
            return a.x < b.right && a.right > b.x && a.y < b.top && a.top > b.y;
        }

        private void SplitFreeRect(IntRect free, IntRect used)
        {
            // 左
            if (used.x > free.x)
                m_freeRects.Add(new IntRect(free.x, free.y, used.x - free.x, free.height));
            // 右
            if (used.right < free.right)
                m_freeRects.Add(new IntRect(used.right, free.y, free.right - used.right, free.height));
            // 下
            if (used.y > free.y)
                m_freeRects.Add(new IntRect(free.x, free.y, free.width, used.y - free.y));
            // 上
            if (used.top < free.top)
                m_freeRects.Add(new IntRect(free.x, used.top, free.width, free.top - used.top));
        }

        /// <summary>
        /// 尝试合并空闲矩形列表中可以合并的矩形对
        /// 两个矩形在一个轴上完全对齐且在另一个轴上相邻时可合并
        /// </summary>
        private void MergeFreeRects()
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < m_freeRects.Count; i++)
                {
                    for (int j = i + 1; j < m_freeRects.Count; j++)
                    {
                        var a = m_freeRects[i];
                        var b = m_freeRects[j];

                        // 水平方向对齐（y 和 height 相同），且水平相邻
                        if (a.y == b.y && a.height == b.height)
                        {
                            // a 在左，b 紧邻右边
                            if (a.right == b.x)
                            {
                                m_freeRects[i] = new IntRect(a.x, a.y, a.width + b.width, a.height);
                                m_freeRects.RemoveAt(j);
                                merged = true;
                                break;
                            }
                            // b 在左，a 紧邻右边
                            if (b.right == a.x)
                            {
                                m_freeRects[i] = new IntRect(b.x, b.y, a.width + b.width, a.height);
                                m_freeRects.RemoveAt(j);
                                merged = true;
                                break;
                            }
                        }

                        // 垂直方向对齐（x 和 width 相同），且垂直相邻
                        if (a.x == b.x && a.width == b.width)
                        {
                            // a 在下，b 紧邻上边
                            if (a.top == b.y)
                            {
                                m_freeRects[i] = new IntRect(a.x, a.y, a.width, a.height + b.height);
                                m_freeRects.RemoveAt(j);
                                merged = true;
                                break;
                            }
                            // b 在下，a 紧邻上边
                            if (b.top == a.y)
                            {
                                m_freeRects[i] = new IntRect(b.x, b.y, a.width, a.height + b.height);
                                m_freeRects.RemoveAt(j);
                                merged = true;
                                break;
                            }
                        }
                    }
                    if (merged) break;
                }
            }
        }

        /// <summary>
        /// 去除冗余：移除被其他空闲矩形完全包含的矩形
        /// 优化版：按面积降序排序后，小矩形只需与前面的大矩形比较
        /// 使用标记数组 + 统一压缩，避免频繁 RemoveAt 的数组搬移开销
        /// </summary>
        private void RemoveRedundant()
        {
            int count = m_freeRects.Count;
            if (count <= 1) return;

            // 按面积降序排序，大矩形在前
            m_freeRects.Sort((a, b) => b.size - a.size);

            // 标记数组，true 表示该矩形被包含、需要移除
            bool[] removed = new bool[count];

            for (int i = count - 1; i > 0; i--)
            {
                if (removed[i]) continue;
                var inner = m_freeRects[i];
                for (int j = 0; j < i; j++)
                {
                    if (!removed[j] && Contains(m_freeRects[j], inner))
                    {
                        removed[i] = true;
                        break;
                    }
                }
            }

            // 统一压缩，一次遍历完成
            int writeIdx = 0;
            for (int i = 0; i < count; i++)
            {
                if (!removed[i])
                {
                    m_freeRects[writeIdx++] = m_freeRects[i];
                }
            }
            m_freeRects.RemoveRange(writeIdx, count - writeIdx);
        }

        private bool Contains(IntRect outer, IntRect inner)
        {
            return inner.x >= outer.x && inner.y >= outer.y
                && inner.right <= outer.right && inner.top <= outer.top;
        }

        public void Dispose()
        {
            if (m_freeRects != null)
            {
                m_freeRects.Clear();
                m_freeRects = null;
            }
        }
    }
}