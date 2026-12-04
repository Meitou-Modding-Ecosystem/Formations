using System.Numerics;

namespace Formations.Tests;

/// <summary>
/// The markers of the places (docs/formations.md "Preview"): a pin standing on each place and an arrow from it toward the front.
/// </summary>
public sealed class FormationMarkersTests
{
    /// <summary>
    /// Where a mesh's own point lands in the world.
    /// </summary>
    static Vector3 At(Matrix4x4 transform, Vector3 local) => Vector3.Transform(local, transform);

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(0.6, -0.8)]
    public void The_arrow_tip_points_the_way_the_formation_faces(double x, double z)
    {
        var facing = new Vector2((float)x, (float)z);

        var tip = Vector3.Transform(-Vector3.UnitX, FormationMarkers.Turn(facing));

        Assert.Equal(facing.X, tip.X, 4);
        Assert.Equal(0, tip.Y, 4);
        Assert.Equal(facing.Y, tip.Z, 4);
    }

    [Fact]
    public void Each_place_gets_a_pin_on_it_and_an_arrow_from_it_toward_the_front()
    {
        var place = new Vector3(100, 20, -50);

        var meshes = FormationMarkers.Meshes([place, place + new Vector3(10, 0, 0)], new Vector2(0, -1), 1);

        Assert.Equal(4, meshes.Count);
        Assert.Equal(FormationMarkers.PinMesh, meshes[0].Mesh);
        Assert.Equal(place, At(meshes[0].Transform, Vector3.Zero));
        Assert.Equal(place.Y + 1.56f * FormationMarkers.PinScale, At(meshes[0].Transform, new(0, 1.56f, 0)).Y, 3);

        Assert.Equal(FormationMarkers.ArrowMesh, meshes[1].Mesh);
        var tail = At(meshes[1].Transform, Vector3.Zero);
        var tip = At(meshes[1].Transform, new(-10, 0, 0));
        Assert.Equal(place + new Vector3(0, FormationMarkers.ArrowLift, 0), tail);
        Assert.Equal(tail.X, tip.X, 3);
        Assert.Equal(tail.Z - 10 * FormationMarkers.ArrowLength, tip.Z, 3);
    }

    [Fact]
    public void The_markers_shrink_with_the_fade()
    {
        var full = FormationMarkers.Meshes([Vector3.Zero], Vector2.UnitX, 1);
        var half = FormationMarkers.Meshes([Vector3.Zero], Vector2.UnitX, 0.5f);

        Assert.Equal(At(full[0].Transform, Vector3.UnitY).Y / 2, At(half[0].Transform, Vector3.UnitY).Y, 4);
    }

    [Fact]
    public void After_the_order_the_markers_fade_out_and_go()
    {
        var markers = new FormationMarkers();
        markers.Show([Vector3.Zero, Vector3.UnitX], Vector2.UnitX);

        markers.Advance(5);
        Assert.True(markers.Shown);

        markers.Fade();
        markers.Advance(FormationMarkers.FadeSeconds / 2);
        Assert.True(markers.Shown);
        markers.Advance(FormationMarkers.FadeSeconds);
        Assert.False(markers.Shown);
    }
}
