using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;

/// <summary>
/// 値としてコピーできる、小さな不変データの宣言を選びます。
/// </summary>
internal static class ValueTypeCandidate
{
    /// <summary>
    /// 継承や状態の共有が必要な型、既定値で生成時の制約を破る型を除きます。
    /// </summary>
    public static bool IsImmutableData(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        if (type.TypeKind != TypeKind.Class || !type.IsSealed || type.IsStatic || type.IsImplicitlyDeclared
            || type.DeclaredAccessibility is not (Accessibility.Internal or Accessibility.Private)
            || type.BaseType?.SpecialType != SpecialType.System_Object
            || type.AllInterfaces.Any(static contract => RequiresIdentity(contract)))
        {
            return false;
        }

        foreach (ISymbol member in type.GetMembers())
        {
            if (member.IsStatic)
            {
                if (member is IMethodSymbol { IsImplicitlyDeclared: false, MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion })
                {
                    return false;
                }

                continue;
            }

            switch (member)
            {
                case IEventSymbol:
                    return false;
                case IFieldSymbol field:
                    if (!field.IsReadOnly || field.IsRequired || IsSharedState(field.Type)
                        || HasUnsafeInitializer(field, cancellationToken))
                    {
                        return false;
                    }

                    break;
                case IPropertySymbol property when !property.IsImplicitlyDeclared:
                    if (property.IsIndexer || property.IsRequired || property.SetMethod is { IsInitOnly: false }
                        || !IsStoredProperty(property, cancellationToken))
                    {
                        return false;
                    }

                    break;
                case IMethodSymbol method when !method.IsImplicitlyDeclared:
                    if (!IsValueOperation(type, method, cancellationToken))
                    {
                        return false;
                    }

                    break;
            }
        }

        return true;
    }

    /// <summary>
    /// 変更通知、列挙状態、リソース管理を伴う契約を判定します。
    /// </summary>
    private static bool RequiresIdentity(INamedTypeSymbol contract) =>
        contract.Name switch
        {
            "IDisposable" or "IAsyncDisposable" => contract.ContainingNamespace.ToDisplayString() == "System",
            "INotifyPropertyChanged" or "INotifyPropertyChanging" => contract.ContainingNamespace.ToDisplayString() == "System.ComponentModel",
            "IEnumerable" or "IEnumerator" => contract.ContainingNamespace.ToDisplayString() == "System.Collections",
            _ => false,
        };

    /// <summary>
    /// 読み取り専用の参照でも、コレクションなどの内容は共有されます。
    /// </summary>
    private static bool IsSharedState(ITypeSymbol type) =>
        type.SpecialType != SpecialType.System_String
        && (type.TypeKind is TypeKind.Array or TypeKind.Delegate or TypeKind.Dynamic
            || type is INamedTypeSymbol named && RequiresIdentity(named)
            || type.AllInterfaces.Any(static contract => RequiresIdentity(contract)));

    /// <summary>
    /// 位置指定のプロパティと、初期化時にだけ設定できる自動プロパティを許可します。
    /// </summary>
    private static bool IsStoredProperty(IPropertySymbol property, CancellationToken cancellationToken)
    {
        return property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) switch
        {
            ParameterSyntax => property.ContainingType.IsRecord,
            PropertyDeclarationSyntax { AccessorList: { } list } declaration =>
                list.Accessors.All(static accessor => accessor.Body is null && accessor.ExpressionBody is null)
                && IsSafeInitializer(declaration.Initializer, property.ContainingType),
            _ => false,
        };
    }

    /// <summary>
    /// フィールド初期化子での引数検証やリソースの生成を見分けます。
    /// </summary>
    private static bool HasUnsafeInitializer(IFieldSymbol field, CancellationToken cancellationToken) =>
        !field.IsImplicitlyDeclared
        && field.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is VariableDeclaratorSyntax variable
        && !IsSafeInitializer(variable.Initializer, field.ContainingType);

    /// <summary>
    /// 初期化子だけを持つクラスは、構造体に変更すると明示的なコンストラクターが必要です。
    /// </summary>
    private static bool IsSafeInitializer(EqualsValueClauseSyntax? initializer, INamedTypeSymbol type) =>
        initializer is null || type.InstanceConstructors.Any(static ctor => !ctor.IsImplicitlyDeclared)
            && !HasGuardOrSideEffect(initializer);

    /// <summary>
    /// 通常の初期化と読み取り専用の計算を許可し、独自の等値性やコピー処理は維持します。
    /// </summary>
    private static bool IsValueOperation(INamedTypeSymbol type, IMethodSymbol method, CancellationToken cancellationToken)
    {
        if (method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet)
        {
            return true;
        }

        if (method.MethodKind == MethodKind.Constructor)
        {
            if (method.DeclaredAccessibility == Accessibility.Private || method.Parameters.IsEmpty
                || method.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, type))
            {
                return false;
            }

            // プライマリコンストラクターの宣言構文は型全体です。初期化子は各メンバーで確認します。
            return method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken)
                is not ConstructorDeclarationSyntax constructor || !HasGuardOrSideEffect(constructor);
        }

        if (method.MethodKind != MethodKind.Ordinary || method.IsVirtual || method.ReturnsVoid
            || method.Name is "Equals" or "GetHashCode" or "Clone" or "Dispose" or "DisposeAsync")
        {
            return false;
        }

        if (method.IsOverride)
        {
            return method.Name == "ToString";
        }

        if (method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not MethodDeclarationSyntax declaration)
        {
            return false;
        }

        ExpressionSyntax? result = declaration.ExpressionBody?.Expression
            ?? (declaration.Body?.Statements is { Count: 1 } statements && statements[0] is ReturnStatementSyntax statement
                ? statement.Expression : null);
        return result is not null && !HasGuardOrSideEffect(result)
            && !result.DescendantNodesAndSelf().Any(static node => node is AssignmentExpressionSyntax or ThisExpressionSyntax);
    }

    /// <summary>
    /// 既定値で迂回できる検証や、単なる値の保持とは限らない処理があれば提案を見送ります。
    /// </summary>
    private static bool HasGuardOrSideEffect(SyntaxNode? node) =>
        node is not null && node.DescendantNodesAndSelf().Any(static child =>
            child is ThrowStatementSyntax or ThrowExpressionSyntax or InvocationExpressionSyntax
                or BaseObjectCreationExpressionSyntax or AnonymousFunctionExpressionSyntax or IfStatementSyntax
            || child.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression
                or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression);
}
