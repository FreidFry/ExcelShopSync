using System;

namespace GeneratorAttributes
{
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public class GenerateStyledPropertyAttribute : Attribute { };
}
