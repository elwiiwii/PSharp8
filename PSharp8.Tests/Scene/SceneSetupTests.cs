using FluentAssertions;
using PSharp8.Scene;
using Xunit;

namespace PSharp8.Tests.Scene;

public class SceneSetupTests
{
    [Fact]
    public void ScaleMode_DefaultsTo_IntegerMultiple()
    {
        var sut = new SceneSetup();

        sut.ScaleMode.Should().Be(ScaleMode.IntegerMultiple);
    }

    [Fact]
    public void ScaleMode_RoundTrips_WhenSetViaConcreteType()
    {
        var sut = new SceneSetup();

        sut.ScaleMode = ScaleMode.HighDef;

        sut.ScaleMode.Should().Be(ScaleMode.HighDef);
    }

    [Fact]
    public void ScaleMode_RoundTrips_WhenSetViaInterface()
    {
        ISceneSetup sut = new SceneSetup();

        sut.ScaleMode = ScaleMode.ClosestFit;

        sut.ScaleMode.Should().Be(ScaleMode.ClosestFit);
    }

    [Fact]
    public void ScaleMode_RoundTrips_Stretch()
    {
        var sut = new SceneSetup();

        sut.ScaleMode = ScaleMode.Stretch;

        sut.ScaleMode.Should().Be(ScaleMode.Stretch);
    }
}
