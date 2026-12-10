using Gym.UI;

namespace Gym.Camera;

/// <summary>
/// The camera's and the photo dialog's strings (moved from the Reception app in v0.8, when the Admin app got the staff
/// photo; <c>ReceptionText</c> keeps its names for them).
/// </summary>
public static class CameraText
{
    public static LocalText CameraSample { get; } = new("Camera off · sample data", "الكاميرا متوقفة · بيانات تجريبية");

    public static LocalText CameraStarting { get; } = new("Starting the camera…", "جارٍ تشغيل الكاميرا…");

    public static LocalText CameraScanning { get; } = new("{0} · scanning", "{0} · جارٍ المسح");

    public static LocalText CameraNone { get; } = new("No camera found", "لم يتم العثور على كاميرا");

    public static LocalText CameraFailed { get; } = new("Camera not available", "الكاميرا غير متاحة");

    public static LocalText CameraFailedWithError { get; } = new("Camera not available: {0}", "الكاميرا غير متاحة: {0}");

    public static LocalText CameraOff { get; } = new("Camera off", "الكاميرا متوقفة");

    public static LocalText ScanHintTitle { get; } = new("Show your QR code to the camera", "اعرض رمز QR أمام الكاميرا");

    public static LocalText ScanHintText { get; } = new("Turn your phone brightness up", "ارفع سطوع شاشة هاتفك");

    public static LocalText ScanHintNoCamera { get; } = new("No camera", "لا توجد كاميرا");

    public static LocalText ScanHintNoCameraText { get; } = new(
        "Type the member number below, or use the barcode scanner.",
        "اكتب رقم المشترك في الأسفل، أو استخدم قارئ الباركود.");

    public static LocalText PhotoHint { get; } = new("Fit the face inside the oval", "اجعل الوجه داخل الإطار");

    public static LocalText PhotoHintNoCamera { get; } = new("Connect a camera to take the photo", "صِل كاميرا لالتقاط الصورة");

    public static LocalText TakePhoto { get; } = new("Take photo", "التقاط صورة");

    public static LocalText Retake { get; } = new("Retake photo", "إعادة الالتقاط");

    public static LocalText NoCameraPicture { get; } = new("The camera has no picture yet.", "لا توجد صورة من الكاميرا بعد.");

    public static LocalText TakePhotoFirst { get; } = new("Take a photo first.", "التقط صورة أولًا.");

    // v0.8: a photo from a file (the staff photo in the Admin app).

    public static LocalText ChooseFile { get; } = new("Choose a file…", "اختيار ملف…");

    public static LocalText TakeOrChooseFirst { get; } = new("Take a photo or choose a file first.", "التقط صورة أو اختر ملفًا أولًا.");

    public static LocalText FileFilter { get; } = new("Photos (JPEG, PNG)|*.jpg;*.jpeg;*.png", "الصور (JPEG، PNG)|*.jpg;*.jpeg;*.png");

    public static LocalText FileTooLarge { get; } = new("The file is larger than 5 MB. Choose a smaller photo.", "حجم الملف أكبر من 5 ميغابايت. اختر صورة أصغر.");

    public static LocalText FileNotPhoto { get; } = new("This file is not a JPEG or PNG photo.", "هذا الملف ليس صورة JPEG أو PNG.");

    public static LocalText FileNotRead { get; } = new("The file could not be read: {0}", "تعذّرت قراءة الملف: {0}");

    public static LocalText FromFile { get; } = new("Photo from the file {0}", "صورة من الملف {0}");
}
