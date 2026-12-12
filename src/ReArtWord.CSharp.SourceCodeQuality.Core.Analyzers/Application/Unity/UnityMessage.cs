using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;

/// <summary>
/// Unityが名前とシグネチャで呼び出すメソッドを判定します。
/// </summary>
internal static class UnityMessage
{
    /// <summary>
    /// 宣言元の型とシグネチャをUnityのメッセージに照らし合わせます。
    /// </summary>
    /// <param name="method">検査するメソッドです。</param>
    /// <param name="unity">参照先のUnityの型情報です。</param>
    /// <returns>Unityから呼ばれるメッセージなら <see langword="true" /> を返します。</returns>
    public static bool IsCallback(IMethodSymbol method, UnitySymbols unity)
    {
        if (method.IsStatic || method.Arity != 0 || method.MethodKind != MethodKind.Ordinary
            || method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            return false;
        }

        if (method.Name is "Awake" or "OnEnable" or "OnDisable" or "OnDestroy" or "OnValidate" or "Reset")
        {
            return method.ReturnsVoid && method.Parameters.IsEmpty
                && (unity.IsMonoBehaviour(method.ContainingType) || unity.IsScriptableObject(method.ContainingType));
        }

        if (!unity.IsMonoBehaviour(method.ContainingType))
        {
            return false;
        }

        if (method.Name == "Start")
        {
            return method.Parameters.IsEmpty && (method.ReturnsVoid
                || method.ReturnType.SpecialType == SpecialType.System_Collections_IEnumerator);
        }

        if (!method.ReturnsVoid || method.Parameters.Any(static p => p.RefKind != RefKind.None))
        {
            return false;
        }

        return method.Parameters.Length switch
        {
            0 => IsParameterlessMessage(method.Name),
            1 => IsSingleParameterMessage(method.Name, method.Parameters[0].Type, unity),
            2 => IsTwoParameterMessage(method, unity),
            _ => false,
        };
    }

    /// <summary>
    /// 引数なしで呼ばれるMonoBehaviourのメッセージを判定します。
    /// </summary>
    /// <param name="name">メソッド名です。</param>
    /// <returns>引数を省略できる衝突通知も含め、一致する場合は <see langword="true" /> を返します。</returns>
    private static bool IsParameterlessMessage(string name)
    {
        return name is "Update" or "LateUpdate" or "FixedUpdate" or "OnApplicationQuit" or "OnGUI"
            or "OnAnimatorMove" or "OnBecameVisible" or "OnBecameInvisible"
            or "OnCollisionEnter" or "OnCollisionStay" or "OnCollisionExit"
            or "OnCollisionEnter2D" or "OnCollisionStay2D" or "OnCollisionExit2D"
            or "OnDrawGizmos" or "OnDrawGizmosSelected" or "OnPreCull" or "OnPreRender" or "OnPostRender"
            or "OnRenderObject" or "OnWillRenderObject" or "OnParticleSystemStopped" or "OnParticleTrigger"
            or "OnParticleUpdateJobScheduled" or "OnTransformChildrenChanged" or "OnTransformParentChanged"
            or "OnBeforeTransformParentChanged" or "OnRectTransformDimensionsChange" or "OnChildRectTransformDimensionsChange"
            or "OnCanvasGroupChanged" or "OnCanvasHierarchyChanged" or "OnDidApplyAnimationProperties"
            or "OnMouseDown" or "OnMouseDrag" or "OnMouseEnter" or "OnMouseExit" or "OnMouseOver"
            or "OnMouseUp" or "OnMouseUpAsButton";
    }

    /// <summary>
    /// 引数が1つのメッセージを引数の型で判定します。
    /// </summary>
    /// <param name="name">メソッド名です。</param>
    /// <param name="type">引数の型です。</param>
    /// <param name="unity">参照先のUnityの型情報です。</param>
    /// <returns>名前と引数の型が一致する場合は <see langword="true" /> を返します。</returns>
    private static bool IsSingleParameterMessage(string name, ITypeSymbol type, UnitySymbols unity)
    {
        switch (name)
        {
            case "OnApplicationFocus":
            case "OnApplicationPause":
                return type.SpecialType == SpecialType.System_Boolean;
            case "OnAnimatorIK":
                return type.SpecialType == SpecialType.System_Int32;
            case "OnJointBreak":
                return type.SpecialType == SpecialType.System_Single;
        }

        string? parameterType = name switch
        {
            "OnCollisionEnter" or "OnCollisionStay" or "OnCollisionExit" => "UnityEngine.Collision",
            "OnCollisionEnter2D" or "OnCollisionStay2D" or "OnCollisionExit2D" => "UnityEngine.Collision2D",
            "OnTriggerEnter" or "OnTriggerStay" or "OnTriggerExit" => "UnityEngine.Collider",
            "OnTriggerEnter2D" or "OnTriggerStay2D" or "OnTriggerExit2D" => "UnityEngine.Collider2D",
            "OnControllerColliderHit" => "UnityEngine.ControllerColliderHit",
            "OnJointBreak2D" => "UnityEngine.Joint2D",
            "OnParticleCollision" => "UnityEngine.GameObject",
            _ => null,
        };

        return parameterType is not null && SymbolEqualityComparer.Default.Equals(type, unity.GetEngineType(parameterType));
    }

    /// <summary>
    /// 画像や音声を処理するメッセージの引数を判定します。
    /// </summary>
    /// <param name="method">検査するメソッドです。</param>
    /// <param name="unity">参照先のUnityの型情報です。</param>
    /// <returns>引数の型と順序が一致する場合は <see langword="true" /> を返します。</returns>
    private static bool IsTwoParameterMessage(IMethodSymbol method, UnitySymbols unity)
    {
        ITypeSymbol first = method.Parameters[0].Type;
        ITypeSymbol second = method.Parameters[1].Type;
        return method.Name switch
        {
            "OnAudioFilterRead" => first is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Single }
                && second.SpecialType == SpecialType.System_Int32,
            "OnRenderImage" => SymbolEqualityComparer.Default.Equals(first, unity.GetEngineType("UnityEngine.RenderTexture"))
                && SymbolEqualityComparer.Default.Equals(first, second),
            _ => false,
        };
    }
}
