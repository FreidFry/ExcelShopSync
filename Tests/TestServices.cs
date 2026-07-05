using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;

namespace Tests
{
    internal static class TestServices
    {
        public static ServiceProvider Build()
        {
            ExcelPackage.License.SetNonCommercialPersonal("Freid4");
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            return services.BuildServiceProvider();
        }
    }
}
