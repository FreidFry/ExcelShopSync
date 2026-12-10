using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    // В netstandard2.0 этого типа нет, а без него не компилируются record и init-свойства.
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }
}
