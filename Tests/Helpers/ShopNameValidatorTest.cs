using Core.Helpers;

namespace Tests.Helpers
{
    public class ShopNameValidatorTest
    {
        [Theory]
        [InlineData("Rozetka")]
        [InlineData("My Shop")]
        [InlineData("Prom.ua")]
        [InlineData("Магазин 1")]
        public void IsValid_FileSafeName_ReturnsTrue(string name) =>
            Assert.True(ShopNameValidator.IsValid(name));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(" leading")]
        [InlineData("trailing ")]
        [InlineData("..")]
        [InlineData("dot.")]
        [InlineData("../escape")]
        [InlineData("a\b")]
        [InlineData("a:b")]
        [InlineData("a\"b")]
        [InlineData("CON")]
        [InlineData("com1")]
        public void IsValid_UnsafeName_ReturnsFalse(string? name) =>
            Assert.False(ShopNameValidator.IsValid(name));
    }
}
