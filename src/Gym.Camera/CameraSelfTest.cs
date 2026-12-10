using Gym.UI;
using OpenCvSharp;

namespace Gym.Camera;

/// <summary>The camera's <c>--self-test</c> check in the apps that use it (Reception, and Admin since v0.8).</summary>
public static class CameraSelfTest
{
    /// <summary>The OpenCV native library loads (when it does not, the camera card says "Camera not available").</summary>
    public static string OpenCvLibrary() =>
        $"OpenCV {Cv2.GetVersionString()}, {SelfTest.LoadedModule("OpenCvSharpExtern.dll")}";
}
