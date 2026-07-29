using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using FastApi_NetCore.RoslynAnalyzers.Common;

namespace FastApi_NetCore.RoslynAnalyzers.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class InternalEnforcementAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(
                DiagnosticDescriptors.HandlerClassMustBeInternalRule,
                DiagnosticDescriptors.HandlerMethodMustBeInternalRule
            );

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
        }

        private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
        {
            var classDeclaration = (ClassDeclarationSyntax)context.Node;
            var semanticModel = context.SemanticModel;

            var classSymbol = semanticModel.GetDeclaredSymbol(classDeclaration);
            if (classSymbol == null) return;

            // Skip if not in a handler namespace or doesn't have handler attributes
            var isHandlerClass = IsHandlerClass(classSymbol);
            if (!isHandlerClass) return;

            // Check if class is public (should be internal)
            if (classDeclaration.Modifiers.Any(m => m.Text == "public"))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.HandlerClassMustBeInternalRule,
                    classDeclaration.Identifier.GetLocation(),
                    classSymbol.Name);
                context.ReportDiagnostic(diagnostic);
            }
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var methodDeclaration = (MethodDeclarationSyntax)context.Node;
            var semanticModel = context.SemanticModel;

            var methodSymbol = semanticModel.GetDeclaredSymbol(methodDeclaration);
            if (methodSymbol == null) return;

            // Skip if method doesn't have RouteConfiguration or is not in a handler class
            var hasRouteConfig = methodDeclaration.AttributeLists
                .SelectMany(al => al.Attributes)
                .Any(attr => attr.Name.ToString().Contains("RouteConfiguration"));

            if (!hasRouteConfig) return;

            var containingSymbol = methodSymbol.ContainingType;
            if (containingSymbol == null) return;

            // Only check if containing class is a handler
            if (!IsHandlerClass(containingSymbol)) return;

            // Check if method is public (should be internal)
            if (methodDeclaration.Modifiers.Any(m => m.Text == "public"))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.HandlerMethodMustBeInternalRule,
                    methodDeclaration.Identifier.GetLocation(),
                    methodSymbol.Name);
                context.ReportDiagnostic(diagnostic);
            }
        }

        private static bool IsHandlerClass(INamedTypeSymbol classSymbol)
        {
            // Check for streaming handler attributes
            var hasWebSocket = classSymbol.GetAttributes()
                .Any(a => a.AttributeClass?.Name.Contains("WebSocket") == true);
            var hasSse = classSymbol.GetAttributes()
                .Any(a => a.AttributeClass?.Name.Contains("Sse") == true);

            // Check for RouteConfiguration on methods
            var hasRouteConfigMethods = classSymbol.GetMembers()
                .OfType<IMethodSymbol>()
                .Any(m => m.GetAttributes()
                    .Any(a => a.AttributeClass?.Name.Contains("RouteConfiguration") == true));

            // Check if inherits from BaseStreamingHandler
            var inheritsFromBaseStreaming = false;
            var baseType = classSymbol.BaseType;
            while (baseType != null && baseType.Name != "object")
            {
                if (baseType.Name == "BaseStreamingHandler")
                {
                    inheritsFromBaseStreaming = true;
                    break;
                }
                baseType = baseType.BaseType;
            }

            return hasWebSocket || hasSse || hasRouteConfigMethods || inheritsFromBaseStreaming;
        }
    }
}
