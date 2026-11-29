using TasksManager.Domain.Common;
using TasksManager.Domain.Rules;

namespace TasksManager.Domain.Tests;

public class WorkflowGraphValidatorTests
{
    [Fact]
    public void ValidateNoDependencyCycle_SelfDependency_ThrowsDependencyCycleException()
    {
        var a = Guid.CreateVersion7();

        var ex = Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(a, a, []));

        Assert.Equal(a, ex.SourceTaskId);
        Assert.Equal(a, ex.TargetTaskId);
    }

    [Fact]
    public void ValidateNoDependencyCycle_DirectTwoNodeCycle_ThrowsDependencyCycleException()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (b, a) };

        Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(a, b, edges));
    }

    [Fact]
    public void ValidateNoDependencyCycle_TransitiveThreeNodeCycle_ThrowsDependencyCycleException()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (b, c), (c, a) };

        Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(a, b, edges));
    }

    [Fact]
    public void ValidateNoDependencyCycle_ValidLinearChain_Succeeds()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (a, b) };

        var exception = Record.Exception(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(b, c, edges));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateNoDependencyCycle_ValidDiamondDag_Succeeds()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var d = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (a, b), (a, c), (b, d) };

        var exception = Record.Exception(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(c, d, edges));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateNoDependencyCycle_UnrelatedCorruptCycleInExistingEdges_TerminatesSafely()
    {
        var x = Guid.CreateVersion7();
        var y = Guid.CreateVersion7();
        var p = Guid.CreateVersion7();
        var q = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (p, q), (q, p) };

        var exception = Record.Exception(() =>
            WorkflowGraphValidator.ValidateNoDependencyCycle(x, y, edges));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateNewDependency_DuplicateEdge_ThrowsDomainValidationException()
    {
        var projectId = Guid.CreateVersion7();
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var edges = new (Guid, Guid)[] { (a, b) };

        Assert.Throws<DomainValidationException>(() =>
            WorkflowGraphValidator.ValidateNewDependency(a, projectId, b, projectId, edges));
    }

    [Fact]
    public void ValidateNewDependency_CrossProject_ThrowsDomainValidationException()
    {
        var project1 = Guid.CreateVersion7();
        var project2 = Guid.CreateVersion7();
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();

        Assert.Throws<DomainValidationException>(() =>
            WorkflowGraphValidator.ValidateNewDependency(a, project1, b, project2, []));
    }

    [Fact]
    public void ValidateNoParentCycle_NullParent_Succeeds()
    {
        var a = Guid.CreateVersion7();

        var exception = Record.Exception(() =>
            WorkflowGraphValidator.ValidateNoParentCycle(a, null, new Dictionary<Guid, Guid?>()));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateNoParentCycle_SelfParent_ThrowsDependencyCycleException()
    {
        var a = Guid.CreateVersion7();

        Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoParentCycle(a, a, new Dictionary<Guid, Guid?>()));
    }

    [Fact]
    public void ValidateNoParentCycle_DirectAndDeepAncestorCycle_ThrowsDependencyCycleException()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        var c = Guid.CreateVersion7();
        var map = new Dictionary<Guid, Guid?>
        {
            [a] = null,
            [b] = a,
            [c] = b
        };

        Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoParentCycle(a, b, map));

        Assert.Throws<DependencyCycleException>(() =>
            WorkflowGraphValidator.ValidateNoParentCycle(a, c, map));
    }

    [Fact]
    public void ValidateNoParentCycle_ValidReparentingToSibling_Succeeds()
    {
        var root = Guid.CreateVersion7();
        var child1 = Guid.CreateVersion7();
        var child2 = Guid.CreateVersion7();
        var map = new Dictionary<Guid, Guid?>
        {
            [root] = null,
            [child1] = root,
            [child2] = root
        };

        var exception = Record.Exception(() =>
            WorkflowGraphValidator.ValidateNoParentCycle(child1, child2, map));

        Assert.Null(exception);
    }
}
