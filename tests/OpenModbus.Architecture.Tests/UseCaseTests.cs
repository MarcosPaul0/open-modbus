using System.Reflection;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Architecture.Tests;

public sealed class UseCaseTests
{
    [Fact(DisplayName = "STRUCT-06 ExecuteAsync is the only public operation of each use case")]
    public void UseCasesHaveOneOperation()
    {
        var names = Repository.SourceFiles("src/OpenModbus.Application", "*.cs")
            .Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == "UseCases")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .ToList();
        var types = typeof(Workspace).Assembly.GetTypes().Where(type => names.Contains(type.Name)).ToList();

        Assert.NotEmpty(names);
        Assert.Equal(names.Count, types.Count);
        Assert.All(types, type => Assert.Equal(["ExecuteAsync"], OperationsOf(type)));
    }

    [Fact(DisplayName = "STRUCT-06 an operation beside ExecuteAsync is found")]
    public void SecondOperationIsFound() => Assert.Equal(["ExecuteAsync", "UndoAsync"], OperationsOf(typeof(TwoOperations)));

    [Fact(DisplayName = "STRUCT-07 the workspace offers no operation on the configuration")]
    public void WorkspaceHasNoOperation()
    {
        Assert.Equal(["Dispose"], OperationsOf(typeof(Workspace)));
        Assert.DoesNotContain(typeof(Workspace).GetProperties(), property => property.SetMethod is { IsPublic: true });
    }

    private static IEnumerable<string> OperationsOf(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal);

    private sealed class TwoOperations
    {
        public Task ExecuteAsync() => Task.CompletedTask;

        public Task UndoAsync() => Task.CompletedTask;
    }
}
