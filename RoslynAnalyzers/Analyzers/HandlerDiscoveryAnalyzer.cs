using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using FastApi_NetCore.RoslynAnalyzers.Common;

namespace FastApi_NetCore.RoslynAnalyzers.Analyzers
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class HandlerDiscoveryAnalyzer : DiagnosticAnalyzer
    {
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(
                DiagnosticDescriptors.StreamingHandlerHasNoOverrideMethodsRule,
                DiagnosticDescriptors.PolicyAttributeButNoRoutesRule
            );

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
        }

        private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
        {
            var classDeclaration = (ClassDeclarationSyntax)context.Node;
            var semanticModel = context.SemanticModel;

            var classSymbol = semanticModel.GetDeclaredSymbol(classDeclaration);
            if (classSymbol == null) return;

            var hasWebSocket = AnalyzerUtils.HasWebSocketAttribute(classDeclaration);
            var hasSse = AnalyzerUtils.HasSseAttribute(classDeclaration);
            var hasStreaming = hasWebSocket || hasSse;

            // FAPI030: Streaming handler has no override methods
            if (hasStreaming)
            {
                if (!AnalyzerUtils.HasStreamingOverrideMethods(classDeclaration))
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.StreamingHandlerHasNoOverrideMethodsRule,
                        classDeclaration.Identifier.GetLocation(),
                        classSymbol.Name);
                    context.ReportDiagnostic(diagnostic);
                }
            }

            // FAPI031: Policy attribute but no routes
            var hasAuthorize = classDeclaration.AttributeLists
                .SelectMany(al => al.Attributes)
                .Any(attr => attr.Name.ToString().Contains("Authorize"));

            var hasRateLimit = classDeclaration.AttributeLists
                .SelectMany(al => al.Attributes)
                .Any(attr => attr.Name.ToString().Contains("RateLimit"));

            var hasIpRange = classDeclaration.AttributeLists
                .SelectMany(al => al.Attributes)
                .Any(attr => attr.Name.ToString().Contains("IpRange"));

            var hasPolicyAttribute = hasAuthorize || hasRateLimit || hasIpRange;

            if (hasPolicyAttribute)
            {
                var hasRouteConfig = classDeclaration.Members
                    .OfType<MethodDeclarationSyntax>()
                    .Any(method => method.AttributeLists
                        .SelectMany(al => al.Attributes)
                        .Any(attr => attr.Name.ToString().Contains("RouteConfiguration")));

                if (!hasRouteConfig)
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.PolicyAttributeButNoRoutesRule,
                        classDeclaration.Identifier.GetLocation(),
                        classSymbol.Name);
                    context.ReportDiagnostic(diagnostic);
                }
            }
        }
    }
}
