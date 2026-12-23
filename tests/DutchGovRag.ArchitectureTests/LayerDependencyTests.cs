using System.Reflection;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure;
using NetArchTest.Rules;

namespace DutchGovRag.ArchitectureTests;

/// <summary>Dependencies point inwards: Api → Infrastructure → Application → Domain.</summary>
public class LayerDependencyTests
{
    private const string ApplicationNamespace = "DutchGovRag.Application";
    private const string InfrastructureNamespace = "DutchGovRag.Infrastructure";
    private const string ApiNamespace = "DutchGovRag.Api";

    private static readonly Assembly Domain = typeof(Law).Assembly;
    private static readonly Assembly Application = typeof(ILawSource).Assembly;
    private static readonly Assembly Infrastructure = typeof(InfrastructureServiceCollection).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    [Test]
    public void Domain_ShouldNotDependOnOtherLayersOrFrameworks() =>
        Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNamespace, InfrastructureNamespace, ApiNamespace, "Microsoft", "Npgsql")
            .ShouldPass();

    [Test]
    public void Application_ShouldNotDependOnOuterLayers() =>
        Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ApiNamespace)
            .ShouldPass();

    [Test]
    public void Application_ShouldNotDependOnPersistenceOrWebFrameworks() =>
        Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Azure")
            .ShouldPass();

    [Test]
    public void Infrastructure_ShouldNotDependOnApi() =>
        Types.InAssembly(Infrastructure)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .ShouldPass();

    [Test]
    public void Api_ShouldNotDependOnDatabaseOrModelLibraries() =>
        Types.InAssembly(Api)
            .ShouldNot()
            .HaveDependencyOnAny("Npgsql", "OllamaSharp")
            .ShouldPass();
}
