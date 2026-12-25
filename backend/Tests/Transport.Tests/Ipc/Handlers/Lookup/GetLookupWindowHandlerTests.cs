using System.Text.Json;
using Core.Models.Business;
using Core.Models.Dtos;

namespace Transport.Tests.Ipc.Handlers
{
    /// <summary>The open windows an area can be made from.</summary>
    public sealed class GetLookupWindowHandlerTests : IAsyncDisposable
    {
        private readonly TestApp _app = new TestApp();

        public GetLookupWindowHandlerTests()
        {
            _app.Windows
                .With(new WindowHandle(1), "chrome", "Swag Labs", processId: 11)
                .With(new WindowHandle(2), "notepad", "todo.txt", processId: 12);
        }

        public ValueTask DisposeAsync()
        {
            return _app.DisposeAsync();
        }

        // A title changes all the time, so a window is picked by its program.
        [Fact]
        public async Task Every_window_comes_front_first_with_its_program()
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.window", new LookupRequestDto());

            response.Data.Select(x => (x.Value, x.Label, x.Description)).ShouldBe([("chrome", "Swag Labs", "chrome"), ("notepad", "todo.txt", "notepad")]);
            JsonElement last = (JsonElement)response.Data[1].ExtraData.ShouldNotBeNull();
            (last.GetProperty("processName").GetString(), last.GetProperty("title").GetString(), last.GetProperty("processId").GetInt32()).ShouldBe(("notepad", "todo.txt", 12));
        }

        [Theory]
        [InlineData("swag", "Swag Labs")]
        [InlineData("NOTE", "todo.txt")]
        [InlineData("neither", null)]
        public async Task What_is_typed_is_looked_for_in_the_title_and_the_program(string typed, string? found)
        {
            LookupResponseDto response = await _app.CallAsync<LookupResponseDto>("Lookup.window", new LookupRequestDto { SearchText = typed });

            (response.Data.SingleOrDefault()?.Label).ShouldBe(found);
            response.TotalRecords.ShouldBe(response.Data.Count);
        }
    }
}
