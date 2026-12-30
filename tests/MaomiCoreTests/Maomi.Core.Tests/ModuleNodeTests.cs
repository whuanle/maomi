using Maomi.Core.Tests.Module1;

namespace Maomi.Core.Tests;

/// <summary>验证依赖节点按模块类型去重.</summary>
public sealed class ModuleNodeTests
{
    /// <summary>哈希值相同的两个不同模块都应保留在依赖树中.</summary>
    [Fact]
    public void HashCollisionKeepsBothDependencies()
    {
        var parent = new ModuleNode(typeof(DModule));
        ModuleNode left = new CollidingNode(typeof(BModule), parent);
        ModuleNode right = new CollidingNode(typeof(CModule), parent);

        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.True(parent.Childs.Add(left));
        Assert.True(parent.Childs.Add(right));
        Assert.False(left.Equals(right));
        Assert.False(left.Equals((object)right));
    }

    /// <summary>同类型的节点即使父节点和子节点不同，也只添加一次.</summary>
    [Fact]
    public void SameModuleIgnoresParentAndChildren()
    {
        var first = new ModuleNode(typeof(BModule), new ModuleNode(typeof(DModule)));
        first.Childs.Add(new ModuleNode(typeof(AModule), first));
        var second = new ModuleNode(typeof(BModule));

        Assert.True(first.Equals(second));
        Assert.True(second.Equals((object)first));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Single(new HashSet<ModuleNode> { first, second });
    }

    /// <summary>空引用和其他类型的对象都不等于模块节点.</summary>
    [Fact]
    public void NullAndUnrelatedObjectsAreNotEqual()
    {
        var node = new ModuleNode(typeof(AModule));
        Assert.False(node.Equals(null));
        Assert.False(node.Equals((object?)null));
        Assert.False(node.Equals(typeof(AModule)));
    }

    private sealed class CollidingNode(Type moduleType, ModuleNode parent) : ModuleNode(moduleType, parent)
    {
        public override int GetHashCode() => 1;
    }
}
