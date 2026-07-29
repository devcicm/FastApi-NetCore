using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using FastApi_NetCore.RoslynAnalyzers.Common;

namespace FastApi_NetCore.RoslynAnalyzers.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class StreamingHandlerAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(
                DiagnosticDescriptors.WebSocketRequiresBaseHandlerRule,
                DiagnosticDescriptors.SseRequiresBaseHandlerRule,
                DiagnosticDescriptors.CannotHaveBothWebSocketAndSseRule,
                DiagnosticDescriptors.StreamingOptionsRequiresStreamingTypeRule,
                DiagnosticDescriptors.PathMustStartWithSlashRule,
                DiagnosticDescriptors.PathCannotHaveDoubleSlashesRule,
                DiagnosticDescriptors.PathCannotHaveSpacesRule,
                DiagnosticDescriptors.AbstractCannotHaveStreamingAttributesRule,
                DiagnosticDescriptors.RouteConfigurationMustReturnTaskRule,
                DiagnosticDescriptors.RouteConfigurationWrongParametersRule,
                DiagnosticDescriptors.RouteConfigurationCannotBeStaticRule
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

            var hasWebSocket = AnalyzerUtils.HasWebSocketAttribute(classDeclaration);
            var hasSse = AnalyzerUtils.HasSseAttribute(classDeclaration);
            var hasStreamingOptions = AnalyzerUtils.HasStreamingOptionsAttribute(classDeclaration);
            var isAbstract = classDeclaration.Modifiers.Any(m => m.Text == "abstract");

            // FAPI007: Cannot have both WebSocket and SSE on same class
            if (hasWebSocket && hasSse)
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.CannotHaveBothWebSocketAndSseRule,
                    classDeclaration.Identifier.GetLocation(),
                    classSymbol.Name);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI012: Abstract class cannot have streaming attributes
            if (isAbstract && (hasWebSocket || hasSse))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.AbstractCannotHaveStreamingAttributesRule,
                    classDeclaration.Identifier.GetLocation(),
                    classSymbol.Name);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI008: StreamingOptions requires WebSocket or SSE
            if (hasStreamingOptions && !hasWebSocket && !hasSse)
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.StreamingOptionsRequiresStreamingTypeRule,
                    classDeclaration.Identifier.GetLocation(),
                    classSymbol.Name);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI005/FAPI006: WebSocket/SSE requires BaseStreamingHandler
            if (hasWebSocket || hasSse)
            {
                if (!AnalyzerUtils.InheritsFromBaseStreamingHandler(classSymbol, semanticModel))
                {
                    var rule = hasWebSocket
                        ? DiagnosticDescriptors.WebSocketRequiresBaseHandlerRule
                        : DiagnosticDescriptors.SseRequiresBaseHandlerRule;

                    var diagnostic = Diagnostic.Create(
                        rule,
                        classDeclaration.Identifier.GetLocation(),
                        classSymbol.Name);
                    context.ReportDiagnostic(diagnostic);
                }
            }

            // FAPI009/FAPI010/FAPI011: Path validation for streaming attributes
            if (hasWebSocket)
            {
                var path = AnalyzerUtils.GetStreamingPath(classDeclaration, "WebSocket");
                if (path != null)
                {
                    ValidatePath(context, classDeclaration, path, "WebSocket");
                }
            }

            if (hasSse)
            {
                var path = AnalyzerUtils.GetStreamingPath(classDeclaration, "Sse");
                if (path != null)
                {
                    ValidatePath(context, classDeclaration, path, "Sse");
                }
            }

            // Check RouteConfiguration on methods for path validation
            foreach (var method in classDeclaration.Members.OfType<MethodDeclarationSyntax>())
            {
                var routeAttr = method.AttributeLists
                    .SelectMany(al => al.Attributes)
                    .FirstOrDefault(a => a.Name.ToString().Contains("RouteConfiguration"));

                if (routeAttr?.ArgumentList?.Arguments.Count >= 1)
                {
                    var pathArg = routeAttr.ArgumentList.Arguments[0];
                    if (pathArg.Expression is LiteralExpressionSyntax literal && literal.Token.Value is string routePath)
                    {
                        ValidatePath(context, method, routePath, "RouteConfiguration");
                    }
                }
            }
        }

        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var methodDeclaration = (MethodDeclarationSyntax)context.Node;
            var semanticModel = context.SemanticModel;

            var methodSymbol = semanticModel.GetDeclaredSymbol(methodDeclaration);
            if (methodSymbol == null) return;

            // Check if method has RouteConfiguration attribute
            var hasRouteConfig = methodDeclaration.AttributeLists
                .SelectMany(al => al.Attributes)
                .Any(attr => attr.Name.ToString().Contains("RouteConfiguration"));

            if (!hasRouteConfig) return;

            var methodName = methodSymbol.Name;

            // FAPI015: RouteConfiguration cannot be static
            if (methodDeclaration.Modifiers.Any(m => m.Text == "static"))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.RouteConfigurationCannotBeStaticRule,
                    methodDeclaration.Identifier.GetLocation(),
                    methodName);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI013: RouteConfiguration must return Task
            var returnType = methodSymbol.ReturnType;
            if (returnType.Name != "Task" && !returnType.Name.StartsWith("Task<"))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.RouteConfigurationMustReturnTaskRule,
                    methodDeclaration.Identifier.GetLocation(),
                    methodName);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI014: RouteConfiguration wrong parameters
            var parameters = methodSymbol.Parameters;
            if (parameters.Length != 1 || parameters[0].Type.Name != "HttpListenerContext")
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.RouteConfigurationWrongParametersRule,
                    methodDeclaration.Identifier.GetLocation(),
                    methodName);
                context.ReportDiagnostic(diagnostic);
            }
        }

        private static void ValidatePath(SyntaxNodeAnalysisContext context, SyntaxNode node, string path, string attributeName)
        {
            // FAPI009: Path must start with slash
            if (!AnalyzerUtils.IsValidPath(path))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.PathMustStartWithSlashRule,
                    node.GetLocation(),
                    path,
                    attributeName);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI010: Path cannot have double slashes
            if (!AnalyzerUtils.HasNoDoubleSlashes(path))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.PathCannotHaveDoubleSlashesRule,
                    node.GetLocation(),
                    path,
                    attributeName);
                context.ReportDiagnostic(diagnostic);
            }

            // FAPI011: Path cannot have spaces
            if (!AnalyzerUtils.HasNoSpaces(path))
            {
                var diagnostic = Diagnostic.Create(
                    DiagnosticDescriptors.PathCannotHaveSpacesRule,
                    node.GetLocation(),
                    path,
                    attributeName);
                context.ReportDiagnostic(diagnostic);
            }
        }
    }
}
