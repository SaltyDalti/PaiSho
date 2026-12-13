using PaiSho.Domain;
using Xunit;

namespace PaiSho.Rules.Tests
{
    public class DragCameraFollowMathTests
    {
        [Fact]
        public void CenterPointer_ProducesNoPush()
        {
            DragCameraFollowMath.ComputeEdgePush(
                500f, 400f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(0f, x);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void LeftRim_PushesNegativeX()
        {
            DragCameraFollowMath.ComputeEdgePush(
                0f, 400f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(-1f, x);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void RightRim_PushesPositiveX()
        {
            DragCameraFollowMath.ComputeEdgePush(
                1000f, 400f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(1f, x, 3);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void TopRim_PushesPositiveY()
        {
            DragCameraFollowMath.ComputeEdgePush(
                500f, 800f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(0f, x);
            Assert.Equal(1f, y, 3);
        }

        [Fact]
        public void BottomRim_PushesNegativeY()
        {
            DragCameraFollowMath.ComputeEdgePush(
                500f, 0f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(0f, x);
            Assert.Equal(-1f, y);
        }

        [Fact]
        public void JustInsideInset_StillZero()
        {
            // inset 0.2 → safe band [200, 800] on width 1000
            DragCameraFollowMath.ComputeEdgePush(
                200f, 400f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(0f, x);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void HalfwayThroughEdgeBand_IsHalfPush()
        {
            // Left band [0, 200]; x=100 → halfway → -0.5
            DragCameraFollowMath.ComputeEdgePush(
                100f, 400f, 1000f, 800f, 0.2f, out float x, out float y);
            Assert.Equal(-0.5f, x);
            Assert.Equal(0f, y);
        }

        [Fact]
        public void IsOutsideSafeInset_MatchesPush()
        {
            Assert.False(DragCameraFollowMath.IsOutsideSafeInset(500f, 400f, 1000f, 800f, 0.2f));
            Assert.True(DragCameraFollowMath.IsOutsideSafeInset(10f, 400f, 1000f, 800f, 0.2f));
        }

        [Fact]
        public void DegenerateScreen_ProducesNoPush()
        {
            DragCameraFollowMath.ComputeEdgePush(
                0f, 0f, 0f, 0f, 0.2f, out float x, out float y);
            Assert.Equal(0f, x);
            Assert.Equal(0f, y);
        }
    }
}
