using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Tests.Shared.Fakes;
using Tests.Shared.Ports;

namespace Business.Tests.Fakes
{
    /// <summary>The elements the other tests are given are found where those of each system are.</summary>
    public sealed class FakeAccessibleElementServiceTests : BaseAccessibleElementServiceTests
    {
        protected override Task<(IAccessibleElementService Elements, Rectangle AddToCart, Rectangle Pay)> OpenAsync()
        {
            Rectangle window = new Rectangle(100, 80, 700, 500);
            Rectangle addToCart = new Rectangle(140, 180, 120, 30);
            Rectangle pay = new Rectangle(140, 260, 120, 30);

            FakeAccessibleElementService elements = new FakeAccessibleElementService();
            elements.OnScreen.Add(new AccessibleElement { Role = "window", Name = "Shop", Bounds = window });
            elements.OnScreen.Add(new AccessibleElement { Role = "button", Name = "Add to cart", Bounds = addToCart });
            elements.OnScreen.Add(new AccessibleElement { Role = "button", Name = "Pay", Bounds = pay });

            return Task.FromResult<(IAccessibleElementService, Rectangle, Rectangle)>((elements, addToCart, pay));
        }
    }
}
