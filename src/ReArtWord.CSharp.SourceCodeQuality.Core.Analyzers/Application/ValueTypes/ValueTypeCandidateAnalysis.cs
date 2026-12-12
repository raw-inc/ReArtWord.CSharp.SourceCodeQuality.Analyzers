using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;

/// <summary>
/// 型の宣言と別ファイルでの使用箇所を突き合わせ、コンパイルの最後に候補だけを報告します。
/// </summary>
internal sealed class ValueTypeCandidateAnalysis
{
    private readonly ConcurrentDictionary<INamedTypeSymbol, Location> candidates = new(SymbolEqualityComparer.Default);
    private readonly ConcurrentDictionary<INamedTypeSymbol, byte> exclusions = new(SymbolEqualityComparer.Default);
    private readonly bool records;
    private readonly bool unityTarget;
    private readonly int limit;
    private readonly UnityStoredTypes? storedTypes;

    /// <summary>
    /// 判定に使う設定とUnityの参照情報を、このコンパイルに限って保持します。
    /// </summary>
    private ValueTypeCandidateAnalysis(Compilation compilation, AnalyzerOptions options, bool records, CancellationToken cancellationToken)
    {
        this.records = records;
        limit = AnalyzerConfigurationReader.GetPositiveIntPropertyValue(
            options, AnalyzerPropertyNames.Raw174MaxEstimatedStructSize, 16, cancellationToken);
        unityTarget = AnalyzerConfigurationReader.GetTargetArchitecture(options, cancellationToken) == TargetArchitecture.Unity;
        if (unityTarget && UnitySymbols.TryCreate(compilation, options, cancellationToken) is { } unity)
        {
            storedTypes = new UnityStoredTypes(unity, compilation);
        }
    }

    /// <summary>
    /// 値型への変更で意味が変わる参照と候補の宣言を、解析順に依存せず収集します。
    /// </summary>
    public static void Register(CompilationStartAnalysisContext context, DiagnosticDescriptor descriptor, bool records)
    {
        ValueTypeCandidateAnalysis analysis = new(context.Compilation, context.Options, records, context.CancellationToken);
        context.RegisterSymbolAction(analysis.CollectType, SymbolKind.NamedType);
        context.RegisterOperationAction(analysis.CheckUse, OperationKind.Conversion, OperationKind.Lock,
            OperationKind.Binary, OperationKind.IsPattern, OperationKind.Coalesce, OperationKind.ConditionalAccess,
            OperationKind.CoalesceAssignment, OperationKind.DefaultValue, OperationKind.Invocation);
        context.RegisterSyntaxNodeAction(analysis.CheckNullableType, SyntaxKind.NullableType);
        context.RegisterSyntaxNodeAction(analysis.CheckGenericType, SyntaxKind.GenericName);
        context.RegisterCompilationEndAction(end => analysis.Report(end, descriptor));
    }

    /// <summary>
    /// 部分宣言のメンバーをまとめて調べ、手書きの宣言位置を一つ選びます。
    /// </summary>
    private void CollectType(SymbolAnalysisContext context)
    {
        INamedTypeSymbol type = (INamedTypeSymbol)context.Symbol;
        storedTypes?.Collect(type);
        if (type.IsRecord != records || unityTarget && type.IsSerializable
            || !ValueTypeCandidate.IsImmutableData(type, context.CancellationToken)
            || !StructSizeEstimate.Fits(type, context.Compilation.Options.Platform, limit))
        {
            return;
        }

        foreach (Location location in type.Locations)
        {
            if (location.SourceTree is { } tree && ProductionCodeFilter.IsProductionCode(tree, context.Compilation))
            {
                candidates.TryAdd(type, location);
                return;
            }
        }
    }

    /// <summary>
    /// null許容参照型は値型への変更で Nullable&lt;T&gt; になり、読み書きの契約が変わります。
    /// </summary>
    private void CheckNullableType(SyntaxNodeAnalysisContext context)
    {
        NullableTypeSyntax syntax = (NullableTypeSyntax)context.Node;
        Exclude(context.SemanticModel.GetTypeInfo(syntax.ElementType, context.CancellationToken).Type);
    }

    /// <summary>
    /// 参照型制約のある型引数や、参照による等値性を使うキーの型を確認します。
    /// </summary>
    private void CheckGenericType(SyntaxNodeAnalysisContext context)
    {
        if (context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol is not INamedTypeSymbol type)
        {
            return;
        }

        for (int i = 0; i < type.TypeArguments.Length; i++)
        {
            if (type.TypeParameters[i].HasReferenceTypeConstraint)
            {
                Exclude(type.TypeArguments[i]);
            }
        }

        if (!records && !type.TypeArguments.IsEmpty && type.Name is "Dictionary" or "HashSet" or "IDictionary" or "ISet"
            && type.ContainingNamespace.ToDisplayString() == "System.Collections.Generic")
        {
            Exclude(type.TypeArguments[0]);
        }
    }

    /// <summary>
    /// 参照比較、null判定、ロック、ボックス化につながる変換を除外します。
    /// </summary>
    private void CheckUse(OperationAnalysisContext context)
    {
        switch (context.Operation)
        {
            case IConversionOperation conversion:
                if (conversion.Operand.ConstantValue is { HasValue: true, Value: null }
                    || conversion.IsTryCast || conversion.Operand.Type?.IsValueType == true)
                {
                    Exclude(conversion.Type);
                }

                if (conversion.Type is { TypeKind: TypeKind.Interface or TypeKind.Dynamic }
                    or { SpecialType: SpecialType.System_Object })
                {
                    Exclude(conversion.Operand.Type);
                }

                break;
            case ILockOperation operation:
                Exclude(operation.LockedValue.Type);
                break;
            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } binary:
                if (!records || binary.LeftOperand.ConstantValue is { HasValue: true, Value: null }
                    || binary.RightOperand.ConstantValue is { HasValue: true, Value: null })
                {
                    Exclude(binary.LeftOperand.Type);
                    Exclude(binary.RightOperand.Type);
                }

                break;
            case IIsPatternOperation pattern:
                Exclude(pattern.Value.Type);
                break;
            case ICoalesceOperation coalesce:
                Exclude(coalesce.Value.Type);
                break;
            case ICoalesceAssignmentOperation assignment:
                Exclude(assignment.Target.Type);
                break;
            case IConditionalAccessOperation access:
                Exclude(access.Operation.Type);
                break;
            case IDefaultValueOperation value:
                Exclude(value.Type);
                break;
            case IInvocationOperation { TargetMethod.Name: "GetHashCode" or "Equals" } equality when !records:
                Exclude(equality.Instance?.Type);
                break;
            case IInvocationOperation { TargetMethod.IsGenericMethod: true } call:
                IMethodSymbol method = call.TargetMethod;
                for (int i = 0; i < method.TypeArguments.Length; i++)
                {
                    if (method.TypeParameters[i].HasReferenceTypeConstraint)
                    {
                        Exclude(method.TypeArguments[i]);
                    }
                }

                break;
        }
    }

    /// <summary>
    /// 宣言が候補になる可能性のある型だけ記録します。
    /// </summary>
    private void Exclude(ITypeSymbol? type)
    {
        if (type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsSealed: true } named
            && named.IsRecord == records && named.DeclaredAccessibility is Accessibility.Internal or Accessibility.Private)
        {
            exclusions.TryAdd(named.OriginalDefinition, 0);
        }
    }

    /// <summary>
    /// 型の使用箇所と保存先の調査が終わってから報告します。
    /// </summary>
    private void Report(CompilationAnalysisContext context, DiagnosticDescriptor descriptor)
    {
        foreach (KeyValuePair<INamedTypeSymbol, Location> candidate in candidates)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!exclusions.ContainsKey(candidate.Key) && storedTypes?.Contains(candidate.Key) != true)
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, candidate.Value, candidate.Key.Name));
            }
        }
    }
}
