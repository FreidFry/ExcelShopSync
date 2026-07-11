namespace SourceGenerators
{
    public readonly record struct PropertyToGenerate(
        string Namespace,
        string ClassName,
        string FieldName,
        string FieldType
    );
}
