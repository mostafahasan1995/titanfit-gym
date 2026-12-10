using System.Runtime.InteropServices;

namespace Gym.UI.Hardware;

/// <summary>
/// The result codes of ZKTeco's ZKFinger SDK (<c>libzkfp.dll</c>, the C API of the ZK9500 and its family). Only the ones
/// this app acts on; the values are those of the SDK's error table as published in ZKTeco's "ZKFinger SDK Development
/// Guide (C API)" appendix and used by the public wrappers listed in docs/PLAN.md (v0.8 part 3).
/// </summary>
public static class ZkfpCodes
{
    /// <summary>ZKFP_ERR_ALREADY_INIT: <c>ZKFPM_Init</c> was called before (not an error).</summary>
    public const int AlreadyInit = 1;

    /// <summary>ZKFP_ERR_OK.</summary>
    public const int Ok = 0;

    /// <summary>ZKFP_ERR_NO_DEVICE.</summary>
    public const int NoDevice = -3;

    /// <summary>ZKFP_ERR_OPEN: the device could not be started.</summary>
    public const int Open = -6;

    /// <summary>ZKFP_ERR_INVALID_HANDLE.</summary>
    public const int InvalidHandle = -7;

    /// <summary>ZKFP_ERR_CAPTURE: no picture captured, i.e. no finger on the sensor yet (the SDK's own demo polls until it changes).</summary>
    public const int Capture = -8;

    /// <summary>ZKFP_ERR_EXTRACT_FP: a poor picture, no template (the finger is asked again).</summary>
    public const int ExtractFailed = -9;

    /// <summary>ZKFP_ERR_BUSY.</summary>
    public const int Busy = -12;

    /// <summary>ZKFP_ERR_FAIL: the operation failed, e.g. <c>ZKFPM_DBIdentify</c> found no template close enough.</summary>
    public const int Fail = -17;

    /// <summary>ZKFP_ERR_MERGE: the three captures could not be merged into one template.</summary>
    public const int Merge = -22;

    /// <summary>The device parameters (<c>ZKFPM_GetParameters</c>): 4-byte little-endian integers, or text.</summary>
    public const int ParamImageWidth = 1;

    public const int ParamImageHeight = 2;

    /// <summary>The image buffer size in bytes.</summary>
    public const int ParamImageSize = 106;

    /// <summary>The product name (text), e.g. the model.</summary>
    public const int ParamProductName = 1102;

    /// <summary>The largest template the SDK writes (MAX_TEMPLATE_SIZE).</summary>
    public const int MaxTemplateSize = 2048;

    /// <summary>The presses the SDK merges into one enrolled template (<c>ZKFPM_DBMerge</c> takes three).</summary>
    public const int EnrollPresses = 3;
}

/// <summary>
/// The ZKFinger SDK's C functions this app calls, one to one (so the reader can be tested with a fake native layer).
/// Handles are the SDK's <c>HANDLE</c>s (0 = none). Return values are <see cref="ZkfpCodes"/> unless said otherwise.
/// </summary>
public interface IZkfpNative
{
    /// <summary><c>int ZKFPM_Init()</c>.</summary>
    int Init();

    /// <summary><c>int ZKFPM_Terminate()</c>.</summary>
    int Terminate();

    /// <summary><c>int ZKFPM_GetDeviceCount()</c>: the number of readers (≥ 0), or an error code.</summary>
    int GetDeviceCount();

    /// <summary><c>HANDLE ZKFPM_OpenDevice(int index)</c>: 0 when it failed.</summary>
    nint OpenDevice(int index);

    /// <summary><c>int ZKFPM_CloseDevice(HANDLE hDevice)</c>.</summary>
    int CloseDevice(nint device);

    /// <summary><c>int ZKFPM_GetParameters(HANDLE hDevice, int nParamCode, unsigned char* paramValue, unsigned int* cbParamValue)</c>.</summary>
    int GetParameters(nint device, int code, byte[] value, ref uint size);

    /// <summary>
    /// <c>int ZKFPM_AcquireFingerprint(HANDLE hDevice, unsigned char* fpImage, unsigned int cbFPImage, unsigned char* fpTemplate,
    /// unsigned int* cbTemplate)</c>: <see cref="ZkfpCodes.Ok"/> with a template, <see cref="ZkfpCodes.Capture"/> while no finger is on it.
    /// </summary>
    int AcquireFingerprint(nint device, byte[] image, byte[] template, ref uint templateSize);

    /// <summary><c>HANDLE ZKFPM_DBInit()</c>: the algorithm cache (matching, merging); 0 when it failed.</summary>
    nint DBInit();

    /// <summary><c>int ZKFPM_DBFree(HANDLE hDBCache)</c>.</summary>
    int DBFree(nint db);

    /// <summary>
    /// <c>int ZKFPM_DBMerge(HANDLE hDBCache, unsigned char* temp1, unsigned char* temp2, unsigned char* temp3, unsigned char* regTemp,
    /// unsigned int* cbRegTemp)</c>: three captures of one finger into the enrolled template.
    /// </summary>
    int DBMerge(nint db, byte[] template1, byte[] template2, byte[] template3, byte[] merged, ref uint mergedSize);

    /// <summary><c>int ZKFPM_DBAdd(HANDLE hDBCache, unsigned int fid, unsigned char* fpTemplate, unsigned int cbTemplate)</c>.</summary>
    int DBAdd(nint db, uint fid, byte[] template);

    /// <summary><c>int ZKFPM_DBClear(HANDLE hDBCache)</c>.</summary>
    int DBClear(nint db);

    /// <summary>
    /// <c>int ZKFPM_DBIdentify(HANDLE hDBCache, unsigned char* fpTemplate, unsigned int cbTemplate, unsigned int* FID, unsigned int* score)</c>:
    /// 1:N; <see cref="ZkfpCodes.Ok"/> with the id and score of the closest template the SDK accepts (its own threshold), else an error.
    /// </summary>
    int DBIdentify(nint db, byte[] template, out uint fid, out uint score);

    /// <summary>
    /// <c>int ZKFPM_DBMatch(HANDLE hDBCache, unsigned char* template1, unsigned int cbTemplate1, unsigned char* template2, unsigned int cbTemplate2)</c>:
    /// 1:1, the score (&gt; 0: the same finger by the SDK's own threshold; 0: not; &lt; 0: an error).
    /// </summary>
    int DBMatch(nint db, byte[] template1, byte[] template2);
}

/// <summary>
/// The real native layer: ZKTeco's <c>libzkfp.dll</c>, installed on the PC with ZKTeco's ZKFinger driver / SDK (never shipped
/// in our setups). Loaded at run time with <see cref="NativeLibrary.TryLoad(string, out nint)"/> (the Windows DLL search
/// path: the app folder, then System32); a PC without it, or a DLL without one of these functions, has no reader.
/// The SDK's functions use __stdcall (the only convention on x64).
/// </summary>
public sealed class ZkfpNative : IZkfpNative
{
    public const string LibraryName = "libzkfp.dll";

    private readonly NoArgs init;
    private readonly NoArgs terminate;
    private readonly NoArgs getDeviceCount;
    private readonly OpenDeviceFn openDevice;
    private readonly HandleFn closeDevice;
    private readonly GetParametersFn getParameters;
    private readonly AcquireFn acquire;
    private readonly HandleOnly dbInit;
    private readonly HandleFn dbFree;
    private readonly MergeFn dbMerge;
    private readonly AddFn dbAdd;
    private readonly HandleFn dbClear;
    private readonly IdentifyFn dbIdentify;
    private readonly MatchFn dbMatch;

    private ZkfpNative(nint library)
    {
        init = Get<NoArgs>(library, "ZKFPM_Init");
        terminate = Get<NoArgs>(library, "ZKFPM_Terminate");
        getDeviceCount = Get<NoArgs>(library, "ZKFPM_GetDeviceCount");
        openDevice = Get<OpenDeviceFn>(library, "ZKFPM_OpenDevice");
        closeDevice = Get<HandleFn>(library, "ZKFPM_CloseDevice");
        getParameters = Get<GetParametersFn>(library, "ZKFPM_GetParameters");
        acquire = Get<AcquireFn>(library, "ZKFPM_AcquireFingerprint");
        dbInit = Get<HandleOnly>(library, "ZKFPM_DBInit");
        dbFree = Get<HandleFn>(library, "ZKFPM_DBFree");
        dbMerge = Get<MergeFn>(library, "ZKFPM_DBMerge");
        dbAdd = Get<AddFn>(library, "ZKFPM_DBAdd");
        dbClear = Get<HandleFn>(library, "ZKFPM_DBClear");
        dbIdentify = Get<IdentifyFn>(library, "ZKFPM_DBIdentify");
        dbMatch = Get<MatchFn>(library, "ZKFPM_DBMatch");
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int NoArgs();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate nint HandleOnly();

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate nint OpenDeviceFn(int index);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int HandleFn(nint handle);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetParametersFn(nint device, int code, [In, Out] byte[] value, ref uint size);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int AcquireFn(nint device, [In, Out] byte[] image, uint imageSize, [In, Out] byte[] template, ref uint templateSize);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int MergeFn(nint db, byte[] template1, byte[] template2, byte[] template3, [In, Out] byte[] merged, ref uint mergedSize);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int AddFn(nint db, uint fid, byte[] template, uint size);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int IdentifyFn(nint db, byte[] template, uint size, out uint fid, out uint score);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int MatchFn(nint db, byte[] template1, uint size1, byte[] template2, uint size2);

    /// <summary>
    /// The SDK of this PC, or null with the reason (not installed, or a version without one of the functions). Never throws.
    /// </summary>
    public static IZkfpNative? TryLoad(out string? problem)
    {
        if (!OperatingSystem.IsWindows())
        {
            problem = "The ZKFinger SDK is for Windows.";
            return null;
        }

        if (!NativeLibrary.TryLoad(LibraryName, typeof(ZkfpNative).Assembly, null, out var library)
            && !NativeLibrary.TryLoad(LibraryName, out library))
        {
            problem = $"{LibraryName} is not installed (ZKTeco's ZKFinger driver / SDK).";
            return null;
        }

        try
        {
            problem = null;
            return new ZkfpNative(library);
        }
        catch (EntryPointNotFoundException ex)
        {
            NativeLibrary.Free(library);
            problem = ex.Message;
            return null;
        }
    }

    public int Init() => init();

    public int Terminate() => terminate();

    public int GetDeviceCount() => getDeviceCount();

    public nint OpenDevice(int index) => openDevice(index);

    public int CloseDevice(nint device) => closeDevice(device);

    public int GetParameters(nint device, int code, byte[] value, ref uint size) => getParameters(device, code, value, ref size);

    public int AcquireFingerprint(nint device, byte[] image, byte[] template, ref uint templateSize) =>
        acquire(device, image, (uint)image.Length, template, ref templateSize);

    public nint DBInit() => dbInit();

    public int DBFree(nint db) => dbFree(db);

    public int DBMerge(nint db, byte[] template1, byte[] template2, byte[] template3, byte[] merged, ref uint mergedSize) =>
        dbMerge(db, template1, template2, template3, merged, ref mergedSize);

    public int DBAdd(nint db, uint fid, byte[] template) => dbAdd(db, fid, template, (uint)template.Length);

    public int DBClear(nint db) => dbClear(db);

    public int DBIdentify(nint db, byte[] template, out uint fid, out uint score) => dbIdentify(db, template, (uint)template.Length, out fid, out score);

    public int DBMatch(nint db, byte[] template1, byte[] template2) => dbMatch(db, template1, (uint)template1.Length, template2, (uint)template2.Length);

    private static T Get<T>(nint library, string name)
        where T : Delegate =>
        NativeLibrary.TryGetExport(library, name, out var address)
            ? Marshal.GetDelegateForFunctionPointer<T>(address)
            : throw new EntryPointNotFoundException($"{LibraryName} has no {name}.");
}
