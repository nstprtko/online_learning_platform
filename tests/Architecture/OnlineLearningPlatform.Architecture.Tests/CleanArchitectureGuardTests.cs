using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NetArchTest.Rules;
using OnlineLearningPlatform.CourseManagement.Domain.Courses;
using OnlineLearningPlatform.Enrollment.Application.Enrollments;
using OnlineLearningPlatform.Enrollment.Application.Payments;
using EnrollmentAggregate =
    OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Architecture.Tests;

public sealed class CleanArchitectureGuardTests
{
    private static readonly string[] ForbiddenDomainDependencies =
    [
        "OnlineLearningPlatform.Enrollment.Application",
        "OnlineLearningPlatform.Enrollment.Infrastructure",
        "OnlineLearningPlatform.Enrollment.Presentation",
        "OnlineLearningPlatform.CourseManagement.Application",
        "OnlineLearningPlatform.CourseManagement.Infrastructure",
        "OnlineLearningPlatform.CourseManagement.Presentation",
        "OnlineLearningPlatform.CourseCatalog.Application",
        "OnlineLearningPlatform.CourseCatalog.Infrastructure",
        "OnlineLearningPlatform.CourseCatalog.Presentation",
        "OnlineLearningPlatform.StudentAccount.Application",
        "OnlineLearningPlatform.StudentAccount.Infrastructure",
        "OnlineLearningPlatform.StudentAccount.Presentation",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "System.Net.Http",
        "Confluent.Kafka",
        "RabbitMQ",
        "MassTransit",
        "NServiceBus",
        "Azure.Messaging.ServiceBus"
    ];

    [Fact]
    public void FF01_DomainAssembliesDoNotDependOnFrameworkOrOuterLayers()
    {
        foreach (var assembly in DomainAssemblies())
        {
            foreach (var dependency in ForbiddenDomainDependencies)
            {
                var result = Types.InAssembly(assembly)
                    .ShouldNot()
                    .HaveDependencyOn(dependency)
                    .GetResult();

                Assert.True(
                    result.IsSuccessful,
                    $"{assembly.GetName().Name} depends on forbidden {dependency}.");
            }
        }
    }

    [Fact]
    public void FF02_DomainPropertiesHaveNoPublicSetters()
    {
        foreach (var assembly in DomainAssemblies())
        {
            var mutableProperties = assembly.GetTypes()
                .SelectMany(type => type.GetProperties(
                    BindingFlags.Public |
                    BindingFlags.Instance |
                    BindingFlags.DeclaredOnly))
                .Where(property => property.SetMethod?.IsPublic == true)
                .Select(property => $"{property.DeclaringType?.FullName}.{property.Name}")
                .ToArray();

            Assert.Empty(mutableProperties);
        }
    }

    [Fact]
    public void DomainExceptionsDeriveFromExplicitExceptionTypes()
    {
        Assert.Equal(
            typeof(ArgumentException),
            typeof(OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentInvariantViolationException)
                .BaseType);
        Assert.Equal(
            typeof(InvalidOperationException),
            typeof(OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentStateConflictException)
                .BaseType);
        Assert.Equal(
            typeof(Exception),
            typeof(OnlineLearningPlatform.Enrollment.Domain.Exceptions.PaymentNotificationRejectedException)
                .BaseType);
    }

    [Fact]
    public void FF02_EnrollmentRejectsInvalidStateWithoutMutation()
    {
        var enrollment = new EnrollmentAggregate(
            Guid.NewGuid(), Guid.NewGuid());
        enrollment.Cancel("No longer available");
        var priorReason = enrollment.CancellationReason;

        var exception = Assert.Throws<
            OnlineLearningPlatform.Enrollment.Domain.Exceptions.EnrollmentStateConflictException>(
            () => enrollment.Cancel("Another reason"));

        Assert.Equal("enrollment.state_conflict", exception.Code);
        Assert.False(enrollment.IsActive);
        Assert.Equal(priorReason, enrollment.CancellationReason);
        Assert.False(enrollment.CanAccessCourse());
    }

    [Fact]
    public void FF02_CourseCannotPublishWithoutDescriptionOrContent()
    {
        var course = new Course("C# fundamentals");

        Assert.Throws<
            OnlineLearningPlatform.CourseManagement.Domain.Exceptions.CourseCannotBePublishedException>(
            () => course.Publish());
        Assert.False(course.IsPublished);
        Assert.Empty(course.Content);
    }

    [Fact]
    public void FF03_ApplicationsDoNotReferenceInfrastructureOrPresentation()
    {
        foreach (var project in ApplicationProjects())
        {
            var references = ReadProjectReferences(project);
            Assert.DoesNotContain(
                references,
                reference =>
                    reference.Contains(".Infrastructure", StringComparison.Ordinal) ||
                    reference.Contains(".Presentation", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void FF03_CommandAndQueryHandlersAreInternalSealed()
    {
        foreach (var assembly in ApplicationAssemblies())
        {
            foreach (var type in assembly.GetTypes().Where(type =>
                         type.Name.EndsWith("CommandHandler", StringComparison.Ordinal) ||
                         type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)))
            {
                Assert.False(type.IsPublic || type.IsNestedPublic, type.FullName);
                Assert.True(type.IsSealed, type.FullName);
            }
        }
    }

    [Fact]
    public void FF03_PresentationControllersDoNotInjectInfrastructureTypes()
    {
        foreach (var assembly in PresentationAssemblies())
        {
            var controllers = assembly.GetTypes().Where(type =>
                type.Namespace?.EndsWith(".Controllers", StringComparison.Ordinal) == true);

            foreach (var controller in controllers)
            {
                foreach (var parameter in controller.GetConstructors()
                             .SelectMany(constructor => constructor.GetParameters()))
                {
                    Assert.DoesNotContain(
                        ".Infrastructure.",
                        parameter.ParameterType.Namespace ?? string.Empty,
                        StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void FF04_AclModelsAndAdaptersAreInternalAndPortsExposeOnlyLocalTypes()
    {
        var infrastructure = Assembly.Load(
            "OnlineLearningPlatform.Enrollment.Infrastructure");
        var implementationTypes = infrastructure.GetTypes().Where(type =>
            type.IsClass &&
            type.Namespace?.StartsWith(
                "OnlineLearningPlatform.Enrollment.Infrastructure",
                StringComparison.Ordinal) == true &&
            type.Name != "DependencyInjection");
        Assert.All(implementationTypes, type =>
            Assert.False(type.IsPublic || type.IsNestedPublic, type.FullName));

        var aclTypes = infrastructure.GetTypes().Where(type =>
            type.Namespace ==
            "OnlineLearningPlatform.Enrollment.Infrastructure.Acl");

        Assert.NotEmpty(aclTypes);
        Assert.All(aclTypes, type =>
        {
            Assert.False(type.IsPublic || type.IsNestedPublic, type.FullName);
            Assert.False(
                type.Name.EndsWith("Dto", StringComparison.Ordinal) &&
                (type.IsPublic || type.IsNestedPublic),
                type.FullName);
        });

        var port = typeof(IEnrollmentPaymentGateway);
        Assert.True(port.IsPublic);
        foreach (var method in port.GetMethods())
        {
            var signatureTypes = method.GetParameters()
                .Select(parameter => parameter.ParameterType)
                .Append(method.ReturnType)
                .SelectMany(FlattenGenericTypes);

            Assert.All(signatureTypes, type =>
            {
                Assert.DoesNotContain(
                    ".Infrastructure.Acl",
                    type.Namespace ?? string.Empty,
                    StringComparison.Ordinal);
                Assert.False(
                    type.Name.EndsWith("Dto", StringComparison.Ordinal) ||
                    type.Name.EndsWith("Request", StringComparison.Ordinal) ||
                    type.Name.EndsWith("Response", StringComparison.Ordinal),
                    type.FullName);
            });
        }
    }

    [Fact]
    public void FF05_ProjectAndNamespaceDependenciesStayWithinEachService()
    {
        var servicesRoot = Path.Combine(FindRepositoryRoot(), "src", "Services");
        foreach (var project in Directory.GetFiles(
                     servicesRoot, "*.csproj", SearchOption.AllDirectories))
        {
            var serviceName = GetServiceName(project);
            foreach (var reference in ReadProjectReferences(project))
            {
                var resolved = Path.GetFullPath(
                    Path.Combine(Path.GetDirectoryName(project)!, reference));
                if (!resolved.Contains(
                        Path.Combine("src", "Services"),
                        StringComparison.Ordinal))
                    continue;

                Assert.Equal(serviceName, GetServiceName(resolved));
            }
        }

        var forbiddenCrossServiceNamespace =
            new Regex(
                @"^\s*using\s+OnlineLearningPlatform\.(Enrollment|CourseManagement|CourseCatalog|StudentAccount)\.",
                RegexOptions.Multiline | RegexOptions.Compiled);
        foreach (var source in Directory.GetFiles(
                     servicesRoot, "*.cs", SearchOption.AllDirectories)
                 .Where(path =>
                     !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                     !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var currentService = GetServiceName(source);
            foreach (Match match in forbiddenCrossServiceNamespace.Matches(
                         File.ReadAllText(source)))
            {
                var referencedService = match.Groups[1].Value;
                Assert.True(
                    currentService == referencedService,
                    $"Cross-service namespace import in {source}: {match.Value.Trim()}");
            }
        }
    }

    [Fact]
    public void FF05_NoCrossServiceDatabaseForeignKeysOrJoinsAreDeclared()
    {
        var servicesRoot = Path.Combine(FindRepositoryRoot(), "src", "Services");
        var sourceFiles = Directory.GetFiles(
                servicesRoot, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(
                servicesRoot, "*.sql", SearchOption.AllDirectories))
            .Where(path =>
                !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToArray();
        var tableDefinitions = sourceFiles
            .SelectMany(file =>
            {
                var service = GetServiceName(file);
                var content = File.ReadAllText(file);
                return Regex.Matches(
                        content,
                        @"(?:ToTable\s*\(\s*|CreateTable\s*\(\s*name:\s*)""([^""]+)""",
                        RegexOptions.IgnoreCase)
                    .Select(match => (Table: match.Groups[1].Value, Service: service));
            })
            .GroupBy(definition => definition.Table, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(definition => definition.Service)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);

        foreach (var (table, owners) in tableDefinitions)
        {
            Assert.True(
                owners.Length == 1,
                $"Table {table} is declared by multiple services: {string.Join(", ", owners)}.");
        }

        foreach (var file in sourceFiles)
        {
            var content = File.ReadAllText(file);
            var service = GetServiceName(file);
            var foreignReferences = Regex.Matches(
                content,
                @"(?:principalTable:\s*|REFERENCES\s+|JOIN\s+)(?:\w+\.)?""?([A-Za-z_][A-Za-z0-9_]*)""?",
                RegexOptions.IgnoreCase);

            foreach (Match reference in foreignReferences)
            {
                if (!tableDefinitions.TryGetValue(
                        reference.Groups[1].Value,
                        out var owners))
                    continue;

                Assert.Contains(service, owners);
            }
        }
    }

    private static IEnumerable<Assembly> DomainAssemblies() =>
    [
        typeof(EnrollmentAggregate).Assembly,
        typeof(Course).Assembly,
        Assembly.Load("OnlineLearningPlatform.CourseCatalog.Domain"),
        Assembly.Load("OnlineLearningPlatform.StudentAccount.Domain")
    ];

    private static IEnumerable<Assembly> ApplicationAssemblies() =>
    [
        typeof(EnrollStudentService).Assembly,
        Assembly.Load("OnlineLearningPlatform.CourseManagement.Application"),
        Assembly.Load("OnlineLearningPlatform.CourseCatalog.Application"),
        Assembly.Load("OnlineLearningPlatform.StudentAccount.Application")
    ];

    private static IEnumerable<Assembly> PresentationAssemblies() =>
    [
        Assembly.Load("OnlineLearningPlatform.Enrollment.Presentation"),
        Assembly.Load("OnlineLearningPlatform.CourseManagement.Presentation"),
        Assembly.Load("OnlineLearningPlatform.CourseCatalog.Presentation"),
        Assembly.Load("OnlineLearningPlatform.StudentAccount.Presentation")
    ];

    private static IEnumerable<string> ApplicationProjects() =>
        Directory.GetFiles(
                Path.Combine(FindRepositoryRoot(), "src", "Services"),
                "*.csproj",
                SearchOption.AllDirectories)
            .Where(path =>
                Path.GetFileName(path).EndsWith(
                    ".Application.csproj",
                    StringComparison.Ordinal));

    private static IEnumerable<string> ReadProjectReferences(string project)
    {
        var document = XDocument.Load(project);
        return document.Descendants("ProjectReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .Where(include => include is not null)
            .Select(include => include!);
    }

    private static string GetServiceName(string path)
    {
        var normalized = path.Replace('\\', '/');
        var marker = "/src/Services/";
        var index = normalized.IndexOf(marker, StringComparison.Ordinal);
        if (index >= 0)
        {
            return normalized[(index + marker.Length)..]
                .Split('/', StringSplitOptions.RemoveEmptyEntries)[0];
        }

        return Path.GetFileName(
            Path.GetDirectoryName(
                Path.GetDirectoryName(path)!)!);
    }

    private static IEnumerable<Type> FlattenGenericTypes(Type type)
    {
        yield return type;
        if (!type.IsGenericType)
            yield break;

        foreach (var argument in type.GetGenericArguments())
            yield return argument;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "OnlineLearningPlatform.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ??
            throw new DirectoryNotFoundException(
                "Could not locate OnlineLearningPlatform.slnx.");
    }
}
