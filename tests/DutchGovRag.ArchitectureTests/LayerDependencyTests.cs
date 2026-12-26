extern alias web;

using System.Reflection;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure;
using DutchGovRag.ServiceDefaults.Telemetry;
using NetArchTest.Rules;

namespace DutchGovRag.ArchitectureTests;

/// <summary>Dependencies point inwards: the hosts (Api and Web) → Infrastructure → Application → Domain.</summary>
public class LayerDependencyTests
{
    private const string ApplicationNamespace = "DutchGovRag.Application";
    private const string InfrastructureNamespace = "DutchGovRag.Infrastructure";
    private const string ApiNamespace = "DutchGovRag.Api";
    private const string WebNamespace = "DutchGovRag.Web";
    private const string ServiceDefaultsNamespace = "DutchGovRag.ServiceDefaults";

    private static readonly Assembly Domain = typeof(Law).Assembly;
    private static readonly Assembly Application = typeof(ILawSource).Assembly;
    private static readonly Assembly Infrastructure = typeof(InfrastructureServiceCollection).Assembly;
    private static readonly Assembly ServiceDefaults = typeof(TelemetryExtensions).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;
    private static readonly Assembly Web = typeof(web::DutchGovRag.Web.Components.Pages.Home).Assembly;

    [Test]
    public void Domain_ShouldNotDependOnOtherLayersOrFrameworks() =>
        Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNamespace, InfrastructureNamespace, ServiceDefaultsNamespace, ApiNamespace, WebNamespace, "Microsoft", "Npgsql")
            .ShouldPass();

    [Test]
    public void Application_ShouldNotDependOnOuterLayers() =>
        Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ServiceDefaultsNamespace, ApiNamespace, WebNamespace)
            .ShouldPass();

    [Test]
    public void Application_ShouldNotDependOnPersistenceOrWebFrameworks() =>
        Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Pgvector", "Azure")
            .ShouldPass();

    /// <summary>Reading mail and answering questions are separate subjects. What they share, such as the limit of the model, is not in a feature.</summary>
    [Test]
    public void Mail_ShouldNotDependOnTheFeaturesForQuestions() =>
        Types.InAssembly(Application)
            .That().ResideInNamespace($"{ApplicationNamespace}.Features.Mail")
            .ShouldNot()
            .HaveDependencyOnAny($"{ApplicationNamespace}.Features.Answers", $"{ApplicationNamespace}.Features.Search", $"{ApplicationNamespace}.Features.Import")
            .ShouldPass();

    [Test]
    public void Infrastructure_ShouldNotDependOnHosts() =>
        Types.InAssembly(Infrastructure)
            .ShouldNot()
            .HaveDependencyOnAny(ServiceDefaultsNamespace, ApiNamespace, WebNamespace)
            .ShouldPass();

    [Test]
    public void ServiceDefaults_ShouldNotDependOnHosts() =>
        Types.InAssembly(ServiceDefaults)
            .ShouldNot()
            .HaveDependencyOnAny(ApiNamespace, WebNamespace)
            .ShouldPass();

    /// <summary>The API and the chat page can change without each other.</summary>
    [Test]
    public void Hosts_ShouldNotDependOnEachOther()
    {
        Types.InAssembly(Api).ShouldNot().HaveDependencyOn(WebNamespace).ShouldPass();
        Types.InAssembly(Web).ShouldNot().HaveDependencyOn(ApiNamespace).ShouldPass();
    }

    [Test]
    public void Hosts_ShouldNotDependOnDatabaseOrModelLibraries() =>
        Types.InAssemblies([Api, Web, ServiceDefaults])
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Npgsql", "Pgvector", "OllamaSharp")
            .ShouldPass();
}
