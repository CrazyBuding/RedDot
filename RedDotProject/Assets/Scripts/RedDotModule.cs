using AppBase.Module;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;


/// <summary>
/// 红点管理器
///  必须执行管理器轮询函数，前缀树中节点信息改变才能通知其父节点，同步所有节点数据
///  RedDotManager.Instance.LateUpdate();
/// 
///  TreeNode node = RedDotManager.Instance.AddListener(Path, ReddotCallback);//添加监听事件
///  int value = RedDotManager.Instance.GetValue(Path);//获取节点的数据
///  RedDotManager.Instance.ChangeValue(Path, value + 1);//直接调用管理器的ChangeValue方法改变根结点的值，红点系统会自动标记父节点并更新父节点的数据，触发父节点的数据改变回调
/// </summary>
/// 
public class RedDotMono : MonoBehaviour
{

    private void LateUpdate()
    {
        Game.RedDotModule?.LateUpdate();
    }
}

public class RedDotModule : MonoModule
{

    protected override void OnInit()
    {
        base.OnInit();
        Game.Event.Subscribe<RedDotNumChangedEvent>(OnRedNumChanged);
        if (GameObject != null)
            GameObject.AddComponent<RedDotMono>();
        destroyObjectOnDestroy = false;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Game.Event.Unsubscribe<RedDotNumChangedEvent>(OnRedNumChanged);
    }


    private void OnRedNumChanged(RedDotNumChangedEvent eve)
    {
        ChangeValue(eve.Path, eve.Num);
    }

    #region 属性

    /// <summary>
    /// 所有节点集合
    /// </summary>
    private Dictionary<string, RedDotTreeNode> m_AllNodes = new();

    /// <summary>
    /// 脏节点集合
    /// 脏节点为值发生改变或子节点值发生改变的节点，需要轮询更新
    /// </summary>
    private HashSet<RedDotTreeNode> m_DirtyNodes = new();

    /// <summary>
    /// 临时脏节点集合
    /// </summary>
    private List<RedDotTreeNode> m_TempDirtyNodes = new();


    /// <summary>
    /// 节点数量改变回调
    /// </summary>
    public Action NodeNumChangeCallback;

    /// <summary>
    /// 节点值改变回调
    /// </summary>
    public Action<RedDotTreeNode, int> NodeValueChangeCallback;

    /// <summary>
    /// 路径分隔字符
    /// </summary>
    public char SplitChar { get; private set; } = '/';

    /// <summary>
    /// 缓存的StringBuild
    /// </summary>
    public StringBuilder CachedSb { get; private set; } = new();

    /// <summary>
    /// 红点树根节点
    /// </summary>
    public RedDotTreeNode Root { get; private set; } = new("Root");

    #endregion

    #region 添加、移除具体节点监听委托的方法

    /// <summary>
    /// 添加节点值监听
    /// </summary>
    public void AddListener(string path, Action<int> callback, bool isUpadetData = false)
    {
        if (callback == null)
        {
            return;
        }

        //获取目标节点，如果没有获取到会自动创建到这个节点并返回
        RedDotTreeNode node = GetTreeNode(path);
        node.AddListener(callback);
        //if(isUpadetData)
        //{
        //    Game.RedDotModule.MarkDirtyNode(node);
        //    Game.RedDotModule.NodeNumChangeCallback?.Invoke();
        //}
    }

    /// <summary>
    /// 移除节点值监听
    /// </summary>
    public void RemoveListener(string path, Action<int> callback)
    {
        if (callback == null)
        {
            return;
        }

        RedDotTreeNode node = GetTreeNode(path);
        node.RemoveListener(callback);
    }

    /// <summary>
    /// 移除所有节点值监听
    /// </summary>
    public void RemoveAllListener(string path = "Root")
    {
        var node = GetTreeNode(path);
        node.RemoveAllListener();
    }

    #endregion

    #region 改变、获取具体节点的值的方法

    /// <summary>
    /// 改变节点值
    /// </summary>
    public void ChangeValue(string path, int newValue)
    {
        var node = GetTreeNode(path);
        node.ChangeValue(newValue);
    }

    /// <summary>
    /// 异步写入大量数据
    /// </summary>
    /// <param name="paths"></param>
    /// <param name="newValue"></param>
    /// <returns></returns>
    public System.Collections.IEnumerator ChangeValueCoroutine(List<string> paths, int newValue)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            if (i % 4096 == 1024)
            {
                yield return null; // 等待一帧，可以避免立即执行下面的代码（可选）
            }

            ChangeValue(paths[i], newValue);
        }
    }

    /// <summary>
    /// 获取节点值
    /// </summary>
    public int GetValue(string path)
    {
        RedDotTreeNode node = GetTreeNode(path);
        if (node == null)
        {
            return 0;
        }

        return node.Value;
    }

    #endregion

    #region 获取（没有则自动添加）、移除具体节点的相关方法

    /// <summary>
    /// 获取节点
    /// 如果根据path不能获取到节点，此方法会根据path一路创建节点直到创建出key值为path的叶子节点
    /// </summary>
    public RedDotTreeNode GetTreeNode(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            //throw new Exception("路径不合法，不能为空");
            return null;
        }

        //尝试获取目标节点，如果获取到就直接返回，没有获取到会执行接下来的代码块创建这个节点及其缺失的父节点
        if (m_AllNodes.TryGetValue(path, out RedDotTreeNode node))
        {
            return node;
        }

        RedDotTreeNode cur = Root; //当前节点为根节点
        int length = path.Length; //路径长度

        int startIndex = 0;

        for (int i = 0; i < length; i++) //遍历路径
        {
            //判断当前字符是否为分隔符，这里每次遇到分隔符都停下来将cur赋值为子结点，没有子结点创建子结点
            if (path[i] == SplitChar)
            {
                if (i == length - 1)
                {
                    throw new Exception("路径不合法，不能以路径分隔符结尾：" + path);
                }

                int endIndex = i - 1; //更新endIndex
                if (endIndex < startIndex)
                {
                    throw new Exception("路径不合法，不能存在连续的路径分隔符或以路径分隔符开头：" + path);
                }

                //获取子结点，没有获取到会自动创建子结点
                RedDotTreeNode child = cur.GetOrAddChild(new RangeString(path, startIndex, endIndex));

                //更新startIndex
                startIndex = i + 1;

                cur = child; //当前节点为子结点，继续查找子结点
            }
        }

        //最后一个节点 直接用length - 1作为endIndex
        RedDotTreeNode target = cur.GetOrAddChild(new RangeString(path, startIndex, length - 1)); //创建目标节点，目标节点是叶子节点

        m_AllNodes.Add(path, target); //添加新创建的节点

        return target;
    }

    /// <summary>
    /// 移除节点
    /// </summary>
    public bool RemoveTreeNode(string path)
    {
        if (!m_AllNodes.ContainsKey(path))
        {
            return false;
        }

        RedDotTreeNode node = GetTreeNode(path);
        m_AllNodes.Remove(path);
        return node.Parent.RemoveChild(new RangeString(node.Name, 0, node.Name.Length - 1));
    }

    /// <summary>
    /// 移除所有节点
    /// </summary>
    public void RemoveAllTreeNode()
    {
        Root.RemoveAllChild();
        m_AllNodes.Clear();
    }

    #endregion


    /// <summary>
    /// 管理器轮询
    /// 在脚本RedDotMono的Update函数中会调用此方法，此方法定时处理脏节点（节点内容或其子节点内容有更改的节点）
    /// 由于脏节点的处理需要一定时间，为了安全性考虑，引入了脏节点缓存，先将要处理的脏节点移动到缓存中，再统一处理缓存中的脏节点
    /// </summary>
    public void LateUpdate()
    {
        if (m_DirtyNodes.Count == 0)
        {
            return;
        }

        m_TempDirtyNodes.Clear(); //清除临时脏节点集合
        foreach (RedDotTreeNode node in m_DirtyNodes)
        {
            m_TempDirtyNodes.Add(node); //将所有脏节点转存到临时脏节点集合中
        }

        m_DirtyNodes.Clear(); //清除脏节点集合

        //处理所有脏节点
        for (int i = 0; i < m_TempDirtyNodes.Count; i++)
        {
            m_TempDirtyNodes[i].ChangeValue();
        }
    }

    /// <summary>
    /// 标记脏节点
    /// </summary>
    public void MarkDirtyNode(RedDotTreeNode node)
    {
        //根结点不能被标记为脏节点
        if (node == null)
        {
            return;
        }

        m_DirtyNodes.Add(node);
    }
}

/// <summary>
/// 树节点
/// </summary>
public class RedDotTreeNode
{
    #region 属性

    /// <summary>
    /// 子节点
    /// </summary>
    private Dictionary<RangeString, RedDotTreeNode> m_Children;

    /// <summary>
    /// 节点值改变回调
    /// </summary>
    private Action<int> m_ChangeCallback;

    /// <summary>
    /// 完整路径
    /// </summary>
    private string m_FullPath;

    /// <summary>
    /// 节点名
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// 完整路径
    /// </summary>
    public string FullPath
    {
        get
        {
            if (string.IsNullOrEmpty(m_FullPath))
            {
                if (Parent == null || Parent == Game.RedDotModule.Root)
                {
                    m_FullPath = Name;
                }
                else
                {
                    m_FullPath = Parent.FullPath + Game.RedDotModule.SplitChar + Name;
                }
            }

            return m_FullPath;
        }
    }

    /// <summary>
    /// 节点值
    /// </summary>
    public int Value { get; private set; }

    /// <summary>
    /// 父节点
    /// </summary>
    public RedDotTreeNode Parent { get; private set; }

    /// <summary>
    /// 子节点
    /// </summary>
    public Dictionary<RangeString, RedDotTreeNode>.ValueCollection Children
    {
        get { return m_Children?.Values; }
    }

    /// <summary>
    /// 子节点数量
    /// </summary>
    public int ChildrenCount
    {
        get
        {
            if (m_Children == null)
            {
                return 0;
            }

            int sum = m_Children.Count;
            foreach (RedDotTreeNode node in m_Children.Values)
            {
                sum += node.ChildrenCount;
            }

            return sum;
        }
    }

    #endregion

    #region Constructors

    public RedDotTreeNode(string name)
    {
        Name = name;
        Value = 0;
        m_ChangeCallback = null;
    }

    public RedDotTreeNode(string name, RedDotTreeNode parent) : this(name)
    {
        Parent = parent;
    }

    #endregion

    #region 节点值改变监听委托的移除、添加等方法，当前节点值发生改动会调用监听方法

    /// <summary>
    /// 添加节点值监听
    /// </summary>
    public void AddListener(Action<int> callback)
    {
        m_ChangeCallback += callback;
    }

    /// <summary>
    /// 移除节点值监听
    /// </summary>
    public void RemoveListener(Action<int> callback)
    {
        m_ChangeCallback -= callback;
    }

    /// <summary>
    /// 移除所有节点值监听
    /// </summary>
    public void RemoveAllListener()
    {
        m_ChangeCallback = null;
    }

    #endregion

    /// <summary>
    /// 改变节点值（使用传入的新值，只能在叶子节点上调用）
    /// 节点值得改变只能从叶子节点开始层层向上传递
    /// </summary>
    public void ChangeValue(int newValue)
    {
        //校验是否叶子节点
        //这个地方可以自行修改，在实际游戏中直接return最好，不要抛错
        if (m_Children != null && m_Children.Count != 0)
        {
            throw new Exception("不允许直接改变非叶子节点的值：" + FullPath);
        }

        //调用真正改变值的方法
        InternalChangeValue(newValue);
    }

    /// <summary>
    /// 改变节点值（根据子节点值计算新值，只对非叶子节点有效）
    /// </summary>
    public void ChangeValue()
    {
        int sum = 0;
        //校验是非叶子节点才进入循环
        if (m_Children != null && m_Children.Count != 0)
        {
            //循环遍历统计子结点中的数据和
            //父节点中的数据始终是所有子结点的数据和
            foreach (KeyValuePair<RangeString, RedDotTreeNode> child in m_Children)
            {
                sum += child.Value.Value;
            }

            InternalChangeValue(sum);
        }
    }

    /// <summary>
    /// 获取子节点，如果不存在则添加
    /// </summary>
    public RedDotTreeNode GetOrAddChild(RangeString key)
    {
        RedDotTreeNode child = GetChild(key);
        if (child == null)
        {
            child = AddChild(key);
        }

        return child;
    }

    /// <summary>
    /// 获取子节点
    /// </summary>
    public RedDotTreeNode GetChild(RangeString key)
    {
        if (m_Children == null)
        {
            return null;
        }

        m_Children.TryGetValue(key, out RedDotTreeNode child);
        return child;
    }

    /// <summary>
    /// 添加子节点
    /// </summary>
    public RedDotTreeNode AddChild(RangeString key)
    {
        if (m_Children == null)
        {
            m_Children = new Dictionary<RangeString, RedDotTreeNode>();
        }
        else if (m_Children.ContainsKey(key))
        {
            throw new Exception("子节点添加失败，不允许重复添加：" + FullPath);
        }

        RedDotTreeNode child = new RedDotTreeNode(key.ToString(), this);
        m_Children.Add(key, child);
        Game.RedDotModule.NodeNumChangeCallback?.Invoke();
        return child;
    }

    /// <summary>
    /// 移除子节点
    /// </summary>
    public bool RemoveChild(RangeString key)
    {
        if (m_Children == null || m_Children.Count == 0)
        {
            return false;
        }

        RedDotTreeNode child = GetChild(key);

        if (child != null)
        {
            //子节点被删除 需要进行一次父节点刷新
            Game.RedDotModule.MarkDirtyNode(this); //当前节点进行脏标记

            m_Children.Remove(key); //移除子节点

            Game.RedDotModule.NodeNumChangeCallback?.Invoke();

            return true;
        }

        return false;
    }

    /// <summary>
    /// 移除所有子节点
    /// </summary>
    public void RemoveAllChild()
    {
        if (m_Children == null || m_Children.Count == 0)
        {
            return;
        }

        m_Children.Clear();
        Game.RedDotModule.MarkDirtyNode(this);
        Game.RedDotModule.NodeNumChangeCallback?.Invoke();
    }

    public override string ToString()
    {
        return FullPath;
    }

    /// <summary>
    /// 改变节点值
    /// </summary>
    private void InternalChangeValue(int newValue)
    {
        //if (Value == newValue)
        //{
        //    return;
        //}

        Value = newValue;
        m_ChangeCallback?.Invoke(newValue);//调用当前节点的值改变回调
        Game.RedDotModule.NodeValueChangeCallback?.Invoke(this, Value);

        //标记父节点为脏节点
        //父节点被标记后，接下来ReddotManager中就会自动更新父节点的值，然后继续标记父节点
        Game.RedDotModule.MarkDirtyNode(Parent);
    }
}

/// <summary>
/// 范围字符串
/// 表示在Source字符串中，从StartIndex到EndIndex范围的字符构成的字符串
/// 作为前缀树的键使用
/// </summary>
public struct RangeString : IEquatable<RangeString>
{
    /// <summary>
    /// 源字符串
    /// </summary>
    private string m_Source;

    /// <summary>
    /// 开始索引
    /// </summary>
    private int m_StartIndex;

    /// <summary>
    /// 结束范围
    /// </summary>
    private int m_EndIndex;

    /// <summary>
    /// 长度
    /// </summary>
    private int m_Length;

    /// <summary>
    /// 源字符串是否为Null或Empty
    /// </summary>
    private bool m_IsSourceNullOrEmpty;

    /// <summary>
    /// 哈希码
    /// </summary>
    private int m_HashCode;

    public RangeString(string source, int startIndex, int endIndex)
    {
        m_Source = source;
        m_StartIndex = startIndex;
        m_EndIndex = endIndex;
        m_Length = endIndex - startIndex + 1;
        m_IsSourceNullOrEmpty = string.IsNullOrEmpty(source);
        m_HashCode = 0;
    }

    public bool Equals(RangeString other)
    {
        bool isOtherNullOrEmpty = string.IsNullOrEmpty(other.m_Source);

        if (m_IsSourceNullOrEmpty && isOtherNullOrEmpty)
        {
            return true;
        }

        if (m_IsSourceNullOrEmpty || isOtherNullOrEmpty)
        {
            return false;
        }

        if (m_Length != other.m_Length)
        {
            return false;
        }

        for (int i = m_StartIndex, j = other.m_StartIndex; i <= m_EndIndex; i++, j++)
        {
            if (m_Source[i] != other.m_Source[j])
            {
                return false;
            }
        }

        return true;
    }

    public override int GetHashCode()
    {
        if (m_HashCode == 0 && !m_IsSourceNullOrEmpty)
        {
            for (int i = m_StartIndex; i <= m_EndIndex; i++)
            {
                m_HashCode = 31 * m_HashCode + m_Source[i];
            }
        }

        return m_HashCode;
    }

    public override string ToString()
    {
        Game.RedDotModule.CachedSb.Clear();
        for (int i = m_StartIndex; i <= m_EndIndex; i++)
        {
            Game.RedDotModule.CachedSb.Append(m_Source[i]);
        }

        string str = Game.RedDotModule.CachedSb.ToString();

        return str;
    }
}