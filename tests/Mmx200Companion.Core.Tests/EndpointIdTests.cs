using Mmx200Companion.Core.Audio;

namespace Mmx200Companion.Core.Tests;

public class EndpointIdTests
{
    [Theory]
    [InlineData("{0.0.0.00000000}.{03974355-2716-4cb8-9290-1a61678792d3}")]
    [InlineData("{0.0.0.00000000}.{03974355-2716-4CB8-9290-1A61678792D3}")]
    public void Finds_guid_in_braces_and_lower_case(string id)
    {
        Assert.True(EndpointId.TryGetGuid(id, out var guid));

        Assert.Equal("{03974355-2716-4cb8-9290-1a61678792d3}", guid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{0.0.0.00000000}")]
    [InlineData("{0.0.0.00000000}.03974355-2716-4cb8-9290-1a61678792d3")]
    [InlineData("{0.0.0.00000000}.{03974355-2716-4cb8-9290-1a61678792d3")]
    [InlineData("{0.0.0.00000000}.{03974355-2716-4cb8-9290}")]
    public void Rejects_id_without_guid(string id)
    {
        Assert.False(EndpointId.TryGetGuid(id, out var guid));

        Assert.Equal("", guid);
    }
}
