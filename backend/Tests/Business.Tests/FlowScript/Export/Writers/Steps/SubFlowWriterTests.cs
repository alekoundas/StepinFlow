using Business.FlowScript.Export.Writers.Steps;
using Business.FlowScript.Models;
using Core.Models.Database;

namespace Business.Tests.FlowScript.Export.Writers.Steps
{
    public sealed class SubFlowWriterTests
    {
        private static readonly FlowStep Pay = new FlowStep { Name = "Pay" };

        [Fact]
        public void A_sub_flow_is_named_for_the_reader_and_found_by_its_id()
        {
            SubFlowReference checkout = new SubFlowReference { Name = "Checkout", PublicId = Guid.Parse("3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d") };

            new SubFlowWriter(Pay, checkout).Write().ShouldBe("Sub Flow        <[ Pay ]>   <[ Checkout ]>   id <[ 3b0c1d52-6f7e-4a8b-9c0d-1e2f3a4b5c6d ]>");
        }

        // A hand-written line may name the flow alone.
        [Fact]
        public void Without_an_id_the_name_stands_alone()
        {
            new SubFlowWriter(Pay, new SubFlowReference { Name = "Checkout" }).Write().ShouldBe("Sub Flow        <[ Pay ]>   <[ Checkout ]>");
        }

        [Fact]
        public void A_step_that_calls_no_flow_leaves_that_quote_empty()
        {
            new SubFlowWriter(Pay, null).Write().ShouldBe("Sub Flow        <[ Pay ]>   <[  ]>");
        }
    }
}
