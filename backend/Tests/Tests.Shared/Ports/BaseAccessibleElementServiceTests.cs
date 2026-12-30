using System.Drawing;
using Core.Models.Business;
using Core.Ports;
using Shouldly;
using Xunit;

namespace Tests.Shared.Ports
{
    /// <summary>
    /// What Business counts on from the elements of any program. Each system's service passes these on a
    /// window that answers as a program's does, and so does the fake that stands in for it.
    /// </summary>
    public abstract class BaseAccessibleElementServiceTests
    {
        /// <summary>A window with the buttons "Add to cart" and "Pay" apart from each other, where each is, and the service to ask.</summary>
        protected abstract Task<(IAccessibleElementService Elements, Rectangle AddToCart, Rectangle Pay)> OpenAsync();

        [Fact]
        public async Task The_answer_is_what_is_at_the_point_with_its_edges()
        {
            (IAccessibleElementService elements, Rectangle addToCart, Rectangle pay) = await OpenAsync();

            AccessibleElement first = elements.ElementAt(MiddleOf(addToCart)).ShouldNotBeNull();
            AccessibleElement second = elements.ElementAt(MiddleOf(pay)).ShouldNotBeNull();

            (first.Role, first.Name, first.Bounds).ShouldBe(("button", "Add to cart", addToCart));
            (second.Role, second.Name, second.Bounds).ShouldBe(("button", "Pay", pay));
        }

        [Fact]
        public async Task A_point_beside_an_element_is_not_on_it()
        {
            (IAccessibleElementService elements, Rectangle addToCart, _) = await OpenAsync();

            AccessibleElement? beside = elements.ElementAt(new Point(addToCart.Right + 2, addToCart.Top + 2));

            beside?.Name.ShouldNotBe("Add to cart");
        }

        private static Point MiddleOf(Rectangle place)
        {
            return new Point(place.Left + place.Width / 2, place.Top + place.Height / 2);
        }
    }
}
