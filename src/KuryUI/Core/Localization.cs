using System.Globalization;
using System.Windows;

namespace KuryUI.Core;

/// <summary>
/// Bilingual localization engine (English &amp; Vietnamese).
/// Populates <c>Str.*</c> resources in <see cref="Application.Current"/> so XAML controls update live,
/// and provides <see cref="Get"/> / <see cref="Pick"/> helpers for C#-constructed UI.
/// </summary>
public static class L
{
    public static bool IsVi => string.Equals(SettingsStore.Current.Language, "vi", StringComparison.OrdinalIgnoreCase);

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(IsVi ? "vi-VN" : "en-US");

    public static event Action LanguageChanged;

    public static string Pick(string en, string vi) => IsVi ? vi : en;

    public static string Get(string key) =>
        Table.TryGetValue(key, out var pair) ? (IsVi ? pair.Vi : pair.En) : key;

    public static string Format(string key, params object[] args) =>
        string.Format(Culture, Get(key), args);

    public static void Apply()
    {
        Loc.Set(IsVi ? "vi" : "en");
        var r = Application.Current?.Resources;
        if (r != null)
        {
            foreach (var (k, v) in Table)
                r["Str." + k] = IsVi ? v.Vi : v.En;
        }
        LanguageChanged?.Invoke();
    }

    public static string ThemeLabel(string value) => value switch
    {
        "Light" => Pick("Light", "Sáng"),
        "Dark" => Pick("Dark", "Tối"),
        "Liquid Glass" => "Liquid Glass",
        _ => Pick("System", "Theo hệ thống"),
    };

    public static string AccentLabel(string value) => value switch
    {
        "Blue" => Pick("Blue", "Xanh dương"),
        "Purple" => Pick("Purple", "Tím"),
        "Pink" => Pick("Pink", "Hồng"),
        "Red" => Pick("Red", "Đỏ"),
        "Orange" => Pick("Orange", "Cam"),
        "Yellow" => Pick("Yellow", "Vàng"),
        "Green" => Pick("Green", "Xanh lá"),
        "Graphite" => Pick("Graphite", "Than chì"),
        _ => Pick("System", "Theo hệ thống"),
    };

    public static string HotCornerLabel(string value) => value switch
    {
        "None" => Pick("None", "Không"),
        "Mission Control" => "Mission Control",
        "Desktop" => Pick("Desktop", "Màn hình nền"),
        "Notification Center" => Pick("Notification Center", "Trung tâm thông báo"),
        "All Apps" => Pick("All Apps", "Tất cả ứng dụng"),
        "Search" => Pick("Search", "Tìm kiếm"),
        "Stage Manager" => "Stage Manager",
        "Start Menu" => "Start Menu",
        "Lock Screen" => Pick("Lock Screen", "Khóa màn hình"),
        "Put Display to Sleep" => Pick("Put Display to Sleep", "Tắt màn hình"),
        _ => value,
    };

    public static string LogoLabel(string value) => value switch
    {
        "Apple" => "Apple",
        "Windows" => "Windows",
        "Custom" => Pick("Custom Image", "Ảnh tùy chỉnh"),
        _ => Pick("Pear (Default)", "Quả lê (Mặc định)"),
    };

    public static string IconStyleLabel(string value) => value switch
    {
        "BigSur" => Pick("Big Sur (rounded tiles)", "Big Sur (khung bo tròn)"),
        "WhiteSur" or "Mixed" => Pick("WhiteSur (Big Sur tile if no match)", "WhiteSur (dùng khung Big Sur nếu chưa có)"),
        _ => Pick("Original", "Mặc định của ứng dụng"),
    };

    public static string ShortcutGroupLabel(string group) => group switch
    {
        "Windows" => Pick("Windows", "Cửa sổ"),
        "System" => Pick("System", "Hệ thống"),
        "Launch" => Pick("Launch", "Mở nhanh"),
        _ => group,
    };

    public static string ShortcutTitle(string id, string fallback)
    {
        if (!IsVi) return fallback;
        if (id.StartsWith("slot-") && int.TryParse(id[5..], out int slot))
            return $"Chuyển tới cửa sổ {slot}";
        if (id.StartsWith("desktop-") && int.TryParse(id[8..], out int d1))
            return $"Chuyển tới màn hình ảo {d1}";
        if (id.StartsWith("movedesktop-") && int.TryParse(id[12..], out int d2))
            return $"Di chuyển cửa sổ sang màn hình ảo {d2}";

        return id switch
        {
            "search" => "Mở tìm kiếm",
            "explorer" => "Mở File Explorer",
            "clipboard" => "Mở lịch sử bảng nhớ tạm",
            "allapps" => "Mở Tất cả ứng dụng",
            "terminal" => "Hiện hoặc ẩn Terminal",
            "terminal-tab" => "Mở tab Terminal mới",
            "controlcenter" => "Bật/tắt Trung tâm điều khiển",
            "missioncontrol" => "Mission Control (tất cả cửa sổ)",
            "stagemanager" => "Bật/tắt Stage Manager",
            "settings" => "Mở Cài đặt KuryUI",
            "darkmode" => "Bật/tắt Chế độ tối",
            "win-left" => "Gắn cửa sổ sang nửa trái",
            "win-right" => "Gắn cửa sổ sang nửa phải",
            "win-top" => "Gắn cửa sổ lên nửa trên",
            "win-bottom" => "Gắn cửa sổ xuống nửa dưới",
            "win-topleft" => "Gắn cửa sổ góc trên trái",
            "win-topright" => "Gắn cửa sổ góc trên phải",
            "win-bottomleft" => "Gắn cửa sổ góc dưới trái",
            "win-bottomright" => "Gắn cửa sổ góc dưới phải",
            "win-center" => "Căn giữa cửa sổ",
            "win-max" => "Phóng to hoặc khôi phục cửa sổ",
            "win-min" => "Thu nhỏ cửa sổ",
            "win-close" => "Đóng cửa sổ",
            "win-display" => "Chuyển cửa sổ sang màn hình tiếp theo",
            "desktop" => "Hiện màn hình nền",
            "lock" => "Khóa màn hình",
            "sleep" => "Ngủ",
            "screenshot" => "Chụp ảnh màn hình",
            "taskmanager" => "Mở Task Manager",
            "volume-up" => "Tăng âm lượng",
            "volume-down" => "Giảm âm lượng",
            "volume-mute" => "Tắt tiếng",
            "media-play" => "Phát hoặc tạm dừng",
            "media-next" => "Bài tiếp theo",
            "media-prev" => "Bài trước",
            "brightness-up" => "Tăng độ sáng",
            "brightness-down" => "Giảm độ sáng",
            "open" => "Mở ứng dụng, tệp, thư mục hoặc trang web",
            "run" => "Chạy lệnh (ẩn cửa sổ)",
            "raise" => "Chuyển tới ứng dụng hoặc khởi chạy nếu chưa mở",
            _ => fallback,
        };
    }

    public static string TerminalKeyTitle(string id, string fallback) => !IsVi ? fallback : id switch
    {
        "new-tab" => "Mở tab mới",
        "new-powershell-tab" => "Mở tab PowerShell mới",
        "shell-menu" => "Chọn shell cho tab mới",
        "close-tab" => "Đóng tab",
        "next-tab" => "Tab tiếp theo",
        "previous-tab" => "Tab trước đó",
        "history" => "Lịch sử lệnh",
        "clear" => "Xóa màn hình",
        "copy" => "Sao chép",
        "paste" => "Dán",
        "zoom-in" => "Phóng to chữ",
        "zoom-out" => "Thu nhỏ chữ",
        "zoom-reset" => "Đặt lại cỡ chữ",
        _ => fallback,
    };

    public static string WgDesc(string alias, string fallback) => !IsVi ? fallback : alias switch
    {
        "l" => "Liệt kê các ứng dụng đã cài",
        "i" => "Cài đặt ứng dụng, ví dụ: wg i vlc",
        "r" => "Gỡ cài đặt ứng dụng",
        "s" => "Tìm kiếm ứng dụng, ví dụ: wg s firefox",
        "sh" => "Xem chi tiết ứng dụng",
        "u" => "Liệt kê hoặc cập nhật ứng dụng (vd: wg u vlc)",
        "ua" => "Cập nhật tất cả ứng dụng",
        "uai" => "Cập nhật tất cả ứng dụng (kể cả chưa rõ phiên bản)",
        "su" => "Làm mới danh mục ứng dụng",
        "sl" => "Liệt kê nguồn ứng dụng",
        "ex" => "Xuất danh sách ứng dụng ra tệp",
        "im" => "Cài đặt ứng dụng từ tệp đã xuất",
        "d" => "Tải bộ cài mà không cài đặt",
        "rp" => "Sửa chữa ứng dụng đã cài",
        "p" => "Liệt kê ứng dụng đã ghim phiên bản",
        "pa" => "Ghim ứng dụng để bỏ qua khi cập nhật",
        "pr" => "Bỏ ghim phiên bản",
        "st" => "Mở tệp cấu hình winget",
        "v" => "Hiển thị phiên bản winget",
        _ => fallback,
    };

    public static (string Title, string Desc) ServiceText(string name, string title, string desc) => !IsVi ? (title, desc) : name switch
    {
        "SysMain" => ("SysMain (Superfetch)", "Tải trước ứng dụng vào RAM. Ít tác dụng trên SSD và tăng đọc ghi ổ đĩa nền."),
        "PhoneSvc" => ("Dịch vụ Điện thoại (Phone Service)", "Chỉ dùng cho tính năng Phone Link và mạng di động."),
        "Spooler" => ("Print Spooler (Dịch vụ In)", "Chỉ cần khi bạn in ấn. Bật lại trước khi sử dụng máy in."),
        _ => (title, desc),
    };

    public static (string Title, string Desc) DebloatText(string id, string title, string desc) => !IsVi ? (title, desc) : id switch
    {
        "telemetry" => ("Thu thập dữ liệu (Telemetry)", "Tắt dữ liệu chẩn đoán Windows, ID quảng cáo, trải nghiệm cá nhân hóa, phản hồi và dịch vụ báo lỗi."),
        "activity" => ("Lịch sử hoạt động", "Ngừng ghi và tải lên lịch sử hoạt động. Lịch sử bảng nhớ tạm vẫn hoạt động bình thường."),
        "consumer" => ("Ứng dụng quảng cáo & gợi ý", "Ngăn Windows tự cài âm thầm các ứng dụng quảng cáo (game, mạng xã hội) và gợi ý Store."),
        "location" => ("Theo dõi vị trí", "Tắt dịch vụ vị trí và cập nhật bản đồ tự động. Thời tiết và bản đồ sẽ không biết vị trí của bạn."),
        "bgapps" => ("Ứng dụng chạy nền (Store)", "Ngăn các ứng dụng Microsoft Store chạy ngầm trong nền."),
        "deliveryopt" => ("Tối ưu hóa phân phối (Delivery Optimization)", "Ngăn Windows dùng băng thông của bạn để tải lên bản cập nhật cho máy khác."),
        "storagesense" => ("Storage Sense", "Ngừng tự động xóa các tệp tạm bằng Storage Sense."),
        "wpbt" => ("Tự cài từ nhà sản xuất khi khởi động (WPBT)", "Ngăn hãng máy tự chạy chương trình hoặc cài phần mềm lúc khởi động mà không hỏi."),
        "devicemeta" => ("Ứng dụng đi kèm thiết bị", "Ngăn Windows tự tải phần mềm phụ hoặc quảng cáo khi cắm thiết bị mới như màn hình."),
        "edge" => ("Tinh gọn Microsoft Edge", "Tắt telemetry Edge, trợ lý mua sắm, bộ sưu tập, phần thưởng, thanh bên và pop-up lần đầu."),
        "brave" => ("Tinh gọn Brave", "Tắt Brave Rewards, Ví, VPN, Leo AI, Tin tức, Talk, Tor và báo cáo sử dụng."),
        "homegallery" => ("Trang chủ & Thư viện Explorer", "Ẩn Home và Gallery khỏi File Explorer và mặc định mở This PC."),
        "windowsai" => ("Tính năng AI của Windows", "Ẩn trang cài đặt thành phần AI và tắt tính năng AI trong Notepad."),
        "bingsearch" => ("Kết quả Bing trong Windows Search", "Ngừng hiển thị kết quả tìm kiếm web từ Bing trong Windows Search."),
        "hibernate" => ("Ngủ đông (Hibernation)", "Tắt chế độ ngủ đông để giải phóng vài GB tệp hiberfil.sys. Đồng thời tắt Khởi động nhanh."),
        "svchostsplit" => ("Tách tiến trình svchost.exe", "Gộp các dịch vụ vào ít tiến trình svchost hơn để tiết kiệm RAM (hiệu quả nhất với máy <= 12 GB RAM)."),
        "searchindex" => ("Lập chỉ mục tìm kiếm Windows", "Dừng dịch vụ Windows Search để giảm tải ổ cứng, nhưng tìm tệp trong Explorer và KuryUI sẽ chậm hơn."),
        _ => (title, desc),
    };

    public static (string Title, string Desc) ExplorerTweakText(int index, string title, string desc) => !IsVi ? (title, desc) : index switch
    {
        0 => ("Làm gọn thanh bên: ẩn Gallery và OneDrive", "Ẩn Gallery và OneDrive khỏi thanh bên trái File Explorer, chỉ giữ Home, Desktop, Downloads, Documents, This PC và Network giống Finder."),
        1 => ("Ẩn phần mở rộng tệp", "Hiển thị \"BaoCao\" thay vì \"BaoCao.docx\" giống mặc định trên macOS Finder."),
        2 => ("Không hiển thị tệp gần đây & thư mục thường dùng", "Giữ Home và Quick Access gọn gàng, không lẫn danh sách tệp/thư mục gần đây."),
        3 => ("Mở File Explorer thẳng vào This PC", "Cửa sổ File Explorer mới mở ngay ở This PC (các ổ đĩa) thay vì Home."),
        _ => (title, desc),
    };

    private static readonly Dictionary<string, (string En, string Vi)> Table = new(StringComparer.Ordinal)
    {
        // Window titles
        ["SettingsTitle"] = ("KuryUI Settings", "Cài đặt KuryUI"),
        ["MenuBarTitle"] = ("KuryUI Menu Bar", "Thanh menu KuryUI"),
        ["DockTitle"] = ("KuryUI Dock", "Thanh Dock KuryUI"),
        ["SearchTitle"] = ("KuryUI Search", "Tìm kiếm KuryUI"),
        ["ControlCenterTitle"] = ("KuryUI Control Center", "Trung tâm điều khiển KuryUI"),
        ["AllAppsTitle"] = ("KuryUI All Apps", "Tất cả ứng dụng KuryUI"),
        ["AboutTitle"] = ("About This PC", "Giới thiệu máy tính này"),
        ["UpdateTitle"] = ("KuryUI Update", "Cập nhật KuryUI"),

        // Tray
        ["TraySearch"] = ("Search…", "Tìm kiếm…"),
        ["TraySettings"] = ("KuryUI Settings…", "Cài đặt KuryUI…"),
        ["TrayQuit"] = ("Quit KuryUI", "Thoát KuryUI"),

        // Settings Navigation
        ["NavGeneral"] = ("General", "Chung"),
        ["NavMenuBar"] = ("Menu Bar", "Thanh menu"),
        ["NavDock"] = ("Dock", "Dock"),
        ["NavDesktop"] = ("Desktop & Stage", "Màn hình & Stage"),
        ["NavWallpaper"] = ("Wallpaper", "Hình nền"),
        ["NavLauncher"] = ("Search", "Tìm kiếm"),
        ["NavShortcuts"] = ("Shortcuts", "Phím tắt"),
        ["NavPerformance"] = ("Performance", "Hiệu năng"),
        ["NavSupport"] = ("Support", "Hỗ trợ"),
        ["NavAbout"] = ("About", "Thông tin"),
        ["NavGeneralDesc"] = ("Start-up, language, look and the Mac features", "Khởi động, ngôn ngữ, giao diện và các tính năng kiểu Mac"),
        ["NavMenuBarDesc"] = ("The bar at the top: items, clock and auto-hide", "Thanh trên cùng: biểu tượng, đồng hồ và tự ẩn"),
        ["NavDockDesc"] = ("Size, magnification, pinned apps and icons", "Kích thước, phóng to, ứng dụng ghim và biểu tượng"),
        ["NavDesktopDesc"] = ("Widgets, Shelf, Stage Manager and hot corners", "Widget, Shelf, Stage Manager và góc nóng"),
        ["NavWallpaperDesc"] = ("Pick a picture for the desktop", "Chọn hình nền cho màn hình"),
        ["NavLauncherDesc"] = ("The search box and All Apps", "Ô tìm kiếm và Tất cả ứng dụng"),
        ["NavShortcutsDesc"] = ("Keyboard shortcuts for KuryUI and the Terminal", "Phím tắt cho KuryUI và Terminal"),
        ["NavPerformanceDesc"] = ("Background services and Windows clean-up", "Dịch vụ chạy nền và dọn dẹp Windows"),
        ["NavSupportDesc"] = ("Help the project", "Ủng hộ dự án"),
        ["NavAboutDesc"] = ("Version, updates and more apps", "Phiên bản, cập nhật và ứng dụng khác"),
        ["SettingsSearch"] = ("Search settings", "Tìm cài đặt"),
        ["SettingsSearchClear"] = ("Clear search", "Xóa tìm kiếm"),
        ["SettingsSearchNone"] = ("No settings match.", "Không có cài đặt nào khớp."),

        // Settings General
        ["GeneralTitle"] = ("General", "Cài đặt chung"),
        ["StartWithWindows"] = ("Start KuryUI when you sign in", "Khởi động KuryUI khi đăng nhập Windows"),
        ["ReplaceStartMenu"] = ("Windows key opens All Apps instead of the Start menu", "Phím Windows mở Tất cả ứng dụng thay vì Start Menu"),
        ["ReplaceStartMenuHint"] = ("Win+S opens KuryUI search and Win+T opens the Terminal.", "Win+S mở tìm kiếm KuryUI và Win+T mở Terminal."),
        ["MacContextMenu"] = ("Mac style right-click menu in File Explorer and on the desktop", "Menu chuột phải kiểu macOS trong File Explorer và Desktop"),
        ["MacContextMenuHint"] = ("Right-click a file, folder or empty space for a simpler menu: Open, Quick Look, Move to Trash, Get Info, New Folder and more. Choose Show More Options, or hold Shift while right-clicking, for the full Windows menu with every app's extra items.",
            "Nhấp chuột phải vào tệp, thư mục hoặc vùng trống để mở menu gọn nhẹ: Mở, Xem nhanh, Chuyển vào Thùng rác, Thông tin, Thư mục mới... Chọn Hiện thêm tùy chọn (hoặc giữ Shift + chuột phải) để mở menu đầy đủ của Windows."),
        ["QuickLook"] = ("Quick Look: press Space on a file to preview it", "Xem nhanh (Quick Look): nhấn Space vào tệp để xem trước"),
        ["QuickLookHint"] = ("Select a file in File Explorer or on the desktop and press Space to preview images, text and code, videos, folders and more without opening them. Press Space or Esc to close.",
            "Chọn tệp trong File Explorer hoặc Desktop và nhấn Space để xem trước ảnh, mã nguồn, văn bản, PDF, video, thư mục mà không cần mở ứng dụng. Nhấn Space hoặc Esc để đóng."),
        ["ShakeToFindCursor"] = ("Shake the mouse to find the pointer", "Lắc chuột để tìm con trỏ"),
        ["ShakeToFindCursorHint"] = ("Wiggle the mouse back and forth quickly and the pointer grows so it is easy to spot.", "Lắc nhanh chuột qua lại để phóng to con trỏ cho dễ nhìn."),
        ["HideTaskbar"] = ("Hide the Windows taskbar while KuryUI is running", "Ẩn thanh tác vụ Windows (Taskbar) khi KuryUI đang chạy"),
        ["HideTaskbarHint"] = ("The taskbar comes back automatically when you quit KuryUI. The Start menu still opens with the Windows key.", "Taskbar sẽ tự động hiện lại khi thoát KuryUI. Start Menu vẫn mở được bằng phím Windows."),

        ["GroupAppearance"] = ("APPEARANCE & LANGUAGE", "GIAO DIỆN & NGÔN NGỮ"),
        ["LanguageLabel"] = ("Language", "Ngôn ngữ"),
        ["AppearanceLabel"] = ("Theme", "Giao diện (Theme)"),
        ["ThemeHint"] = ("Choose System, Light, Dark, or Liquid Glass for translucent glass Dock & action buttons.", "Chọn Theo hệ thống, Sáng, Tối hoặc Liquid Glass cho hiệu ứng kính lỏng trên Dock và các nút tác vụ."),
        ["AccentLabel"] = ("Accent color", "Màu nhấn"),
        ["UseBlur"] = ("Translucent, blurred backgrounds", "Nền mờ trong suốt (Blur)"),
        ["TerminalOpacity"] = ("Terminal opacity", "Độ mờ đục của Terminal"),
        ["Transparent"] = ("Transparent", "Trong suốt"),
        ["Solid"] = ("Solid", "Đậm đặc"),
        ["TerminalShell"] = ("Terminal shell", "Shell mặc định của Terminal"),
        ["TerminalShellAuto"] = ("Automatic (Bash if installed)", "Tự động (ưu tiên Bash nếu có)"),
        ["TerminalShellHint"] = ("The shell KuryUI Terminal starts with. If you type the name of another shell in the terminal (bash, zsh, fish, pwsh…), it is remembered here for next time.",
            "Shell khởi chạy cùng KuryUI Terminal. Nếu bạn gõ tên shell khác trong terminal (bash, zsh, fish, pwsh…), lựa chọn đó sẽ được ghi nhớ cho lần sau."),
        ["TransparencyWarning"] = ("Windows \"Transparency effects\" is off (Battery saver can also turn it off), so blur can't be shown. KuryUI uses transparent backgrounds instead.",
            "Tính năng \"Transparency effects\" của Windows đang tắt (hoặc do Tiết kiệm pin), nên không thể hiển thị hiệu ứng mờ. KuryUI tạm dùng nền trong suốt thay thế."),
        ["TurnOnTransparency"] = ("Turn on Transparency effects", "Bật Transparency effects"),

        // Settings Menu Bar
        ["MenuBarSection"] = ("Menu Bar", "Thanh menu"),
        ["MenuBarEnabled"] = ("Show the menu bar", "Hiển thị thanh menu"),
        ["MenuBarAllDisplays"] = ("Show on all displays", "Hiển thị trên tất cả màn hình"),
        ["MenuBarAutoHide"] = ("Automatically hide and show the menu bar", "Tự động ẩn và hiện thanh menu"),
        ["MenuBarAutoHideHint"] = ("Move the pointer to the very top of the screen to bring it back.", "Đưa con trỏ chuột lên mép trên cùng màn hình để hiện lại."),
        ["GroupLogo"] = ("TOP-LEFT CORNER ICON", "BIỂU TƯỢNG GÓC TRÊN BÊN TRÁI"),
        ["LogoStyleLabel"] = ("Icon style", "Kiểu biểu tượng"),
        ["LogoHint"] = ("Choose Pear, Apple, Windows, or upload any custom PNG/JPG/ICO image for the top-left Menu Bar button.",
            "Chọn logo Quả lê, Apple, Windows hoặc tải lên bất kỳ ảnh PNG/JPG/ICO nào cho góc trên bên trái thanh menu."),
        ["ChooseImage"] = ("Choose Image…", "Chọn ảnh…"),
        ["ResetLogo"] = ("Reset", "Mặc định"),
        ["GroupClock"] = ("CLOCK", "ĐỒNG HỒ"),
        ["ClockShowDate"] = ("Show the date", "Hiển thị ngày tháng"),
        ["ClockShowSeconds"] = ("Show seconds", "Hiển thị giây"),
        ["Clock24Hour"] = ("Use a 24 hour clock", "Dùng định dạng 24 giờ"),
        ["GroupStatusItems"] = ("STATUS ITEMS", "BIỂU TƯỢNG TRẠNG THÁI"),
        ["ShowBatteryPercent"] = ("Show battery percentage", "Hiển thị phần trăm pin"),
        ["ClipboardHistory"] = ("Clipboard history (text only, kept until you clear it)", "Lịch sử bảng nhớ tạm (chỉ văn bản, lưu cho đến khi bạn xóa)"),

        // Settings Dock
        ["DockSection"] = ("Dock", "Thanh Dock"),
        ["DockEnabled"] = ("Show the Dock", "Hiển thị thanh Dock"),
        ["SizeLabel"] = ("Size", "Kích thước"),
        ["SmallLabel"] = ("Small", "Nhỏ"),
        ["LargeLabel"] = ("Large", "Lớn"),
        ["DockMagnification"] = ("Magnification", "Phóng to khi di chuột"),
        ["MagnifiedSize"] = ("Magnified size", "Kích thước phóng to"),
        ["MinLabel"] = ("Min", "Tối thiểu"),
        ["MaxLabel"] = ("Max", "Tối đa"),
        ["DockAutoHide"] = ("Automatically hide and show the Dock", "Tự động ẩn và hiện thanh Dock"),
        ["DockShowRunningApps"] = ("Show running apps that aren't in the Dock", "Hiển thị ứng dụng đang chạy chưa được ghim"),
        ["GroupDockApps"] = ("APPS IN THE DOCK", "ỨNG DỤNG TRONG DOCK"),
        ["MoveUp"] = ("Move Up", "Chuyển lên"),
        ["MoveDown"] = ("Move Down", "Chuyển xuống"),
        ["Remove"] = ("Remove", "Xóa"),
        ["AddProgramFile"] = ("Add Program File…", "Thêm tệp chương trình…"),
        ["SyncFromTaskbar"] = ("Sync from Taskbar", "Đồng bộ từ Taskbar"),
        ["Reset"] = ("Reset", "Đặt lại"),
        ["ChooseInstalledApp"] = ("Choose an installed app…", "Chọn ứng dụng đã cài…"),
        ["AddToDock"] = ("Add to Dock", "Thêm vào Dock"),

        // Settings Desktop & Stage
        ["DesktopSection"] = ("Desktop & Stage Manager", "Màn hình & Stage Manager"),
        ["LeftEdgeSwitcher"] = ("Left-edge quick window switcher (hover left edge)", "Chuyển cửa sổ nhanh khi di chuột vào cạnh trái"),
        ["LeftEdgeSwitcherHint"] = ("Push the pointer to the left edge of the screen to reveal tilted live previews of open windows for quick switching, without hiding or minimizing other windows.",
            "Đưa con trỏ chuột sát mép trái màn hình để hiện các thẻ xem trước nghiêng 3D của những cửa sổ đang mở giúp chuyển tab/ứng dụng nhanh, mà không thu nhỏ các cửa sổ khác."),
        ["StageManagerLabel"] = ("Stage Manager", "Stage Manager"),
        ["StageManagerHint"] = ("Keeps the app you're using in the center. Other recent apps are tucked into a strip of live thumbnails on the left; click one to switch. Primary display only.",
            "Giữ ứng dụng đang dùng ở trung tâm; các ứng dụng khác tự thu nhỏ sang dải xem trước bên trái. Chỉ hoạt động trên màn hình chính."),
        ["GroupAllApps"] = ("ALL APPS", "TẤT CẢ ỨNG DỤNG"),
        ["DockShowAllApps"] = ("Show All Apps in the Dock", "Hiện nút Tất cả ứng dụng trên Dock"),
        ["KeyboardShortcut"] = ("Keyboard shortcut", "Phím tắt"),
        ["GroupHotCorners"] = ("HOT CORNERS", "GÓC NÓNG (HOT CORNERS)"),
        ["HotCornersHint"] = ("Push the pointer into a corner of the screen to trigger an action. Mission Control shows all open windows.",
            "Đưa con trỏ chuột vào góc màn hình để kích hoạt thao tác nhanh. Mission Control hiển thị toàn bộ cửa sổ đang mở."),
        ["GroupFileExplorer"] = ("FILE EXPLORER", "FILE EXPLORER"),
        ["FileExplorerHint"] = ("Make File Explorer feel more like Finder. Each option can be switched back off. New File Explorer windows pick the change up, so close and reopen any that are open.",
            "Tinh chỉnh File Explorer giống Finder hơn. Mỗi tùy chọn đều có thể bật/tắt lại; hãy mở cửa sổ Explorer mới để áp dụng."),

        // Settings Wallpaper
        ["WallpaperSection"] = ("Wallpaper", "Hình nền"),
        ["WallpaperHint"] = ("Default wallpapers of macOS, Windows (XP to 11) and Linux (Ubuntu, Fedora, Pop!_OS, elementary OS, KDE Plasma), fetched from public collections on GitHub when you open this page. Previews are saved on this PC; the full image downloads only when you pick it.",
            "Bộ hình nền mặc định của macOS, Windows và Linux tải từ GitHub khi mở trang này. Ảnh thu nhỏ được lưu đệm trên máy; ảnh gốc chỉ tải về khi bạn chọn."),

        // Settings Search / Launcher
        ["SearchSection"] = ("Search", "Tìm kiếm"),
        ["LauncherEnabled"] = ("Enable the search launcher", "Bật thanh tìm kiếm nhanh"),
        ["LauncherSearchFiles"] = ("Include files from your user folder (Windows Search index)", "Tìm cả tệp trong thư mục người dùng (Windows Search)"),
        ["SearchHint"] = ("Search apps, settings pages, files and commands. Type math like 12*(3+4) for instant answers. Ctrl+Enter shows a result in File Explorer.",
            "Tìm ứng dụng, trang cài đặt, tệp và lệnh nhanh. Nhập phép tính như 12*(3+4) để tính ngay. Nhấn Ctrl+Enter để mở thư mục chứa tệp."),
        ["HotkeyError"] = ("That shortcut is already used by another app. Pick a different one.", "Phím tắt này đã bị ứng dụng khác chiếm. Hãy chọn tổ hợp khác."),

        // Settings Shortcuts
        ["ShortcutsSection"] = ("Shortcuts", "Phím tắt"),
        ["ShortcutsHint"] = ("Make your own keyboard shortcuts, like key bindings on Linux: open apps, tile windows, run commands, control volume and more. They work everywhere, even with the Windows key (for example Win+Alt+Left). They stay quiet in full screen apps.",
            "Tạo phím tắt tùy chỉnh kiểu Linux WM: mở ứng dụng, chia cửa sổ, chạy lệnh, chỉnh âm lượng... Hoạt động toàn hệ thống (kể cả phím Win) và tự tạm ngưng trong game/video toàn màn hình."),
        ["VirtualDesktopShortcuts"] = ("Win+1 … Win+0 switch desktops, Win+Shift+1 … 0 move the window", "Win+1 … Win+0 chuyển màn hình ảo, Win+Shift+1 … 0 chuyển cửa sổ sang"),
        ["VirtualDesktopShortcutsHint"] = ("Like workspaces in Hyprland, on Windows' virtual desktops: Win+3 jumps to desktop 3, Win+Shift+3 moves the window in front to desktop 3 and goes there. A desktop that does not exist yet is created. Moving windows needs Windows 11 24H2 or newer.",
            "Giống workspace trên Hyprland: Win+3 nhảy tới desktop 3, Win+Shift+3 đưa cửa sổ đang chọn sang desktop 3. Nếu chưa có desktop đó sẽ tự tạo. Chuyển cửa sổ cần Windows 11 24H2 trở lên."),
        ["WindowNumberShortcuts"] = ("Alt+1 … Alt+0 switch to numbered windows", "Alt+1 … Alt+0 chuyển nhanh tới cửa sổ theo số thứ tự"),
        ["WindowNumberShortcutsHint"] = ("The windows of the current desktop are numbered in Dock order, left to right (pinned apps first, then the other running apps; an app with several windows counts each one). Alt+1 jumps to window 1 … Alt+9 to window 9, Alt+0 to window 10. A number with no window does nothing.",
            "Các cửa sổ trên desktop hiện tại được đánh số theo thứ tự Dock từ trái sang phải. Alt+1 tới cửa sổ 1 … Alt+0 tới cửa sổ 10."),
        ["GroupTerminalCommands"] = ("TERMINAL COMMANDS", "LỆNH TERMINAL"),
        ["TerminalCommandsHint"] = ("Available in KuryUI Terminal (Win+T), in any shell. Type wg on its own to see this list there. Anything else after wg is passed straight to winget.",
            "Dùng được trong KuryUI Terminal (Win+T) ở mọi shell. Gõ wg để xem danh sách; mọi tham số khác sau wg được chuyển thẳng cho winget."),
        ["GroupYourShortcuts"] = ("YOUR SHORTCUTS", "PHÍM TẮT CỦA BẠN"),
        ["AddShortcut"] = ("Add Shortcut…", "Thêm phím tắt…"),
        ["ResetDefaults"] = ("Reset to Defaults", "Khôi phục mặc định"),
        ["TerminalShortcutsSection"] = ("Terminal shortcuts", "Phím tắt Terminal"),
        ["TerminalShortcutsHint"] = ("The keys used inside KuryUI Terminal. They work when the terminal is in front. To change how the terminal is opened and hidden (Win+T), edit the \"Show or hide Terminal\" shortcut above.",
            "Phím tắt sử dụng bên trong KuryUI Terminal. Để đổi phím bật/ẩn Terminal (Win+T), hãy sửa mục \"Hiện hoặc ẩn Terminal\" phía trên."),
        ["ResetTerminalShortcuts"] = ("Reset Terminal Shortcuts", "Đặt lại phím tắt Terminal"),
        ["NoShortcutsYet"] = ("No shortcuts yet. Add one to get started.", "Chưa có phím tắt nào. Nhấn Thêm phím tắt để tạo."),
        ["Edit"] = ("Edit", "Sửa"),
        ["ChangeEllipsis"] = ("Change…", "Đổi…"),
        ["UnknownAction"] = ("Unknown action", "Hành động không xác định"),

        // Settings Performance
        ["PerformanceSection"] = ("Performance", "Hiệu năng"),
        ["PerformanceHint"] = ("Optional Windows background services you can turn off to free memory and CPU. Tick a service and press Apply. Windows asks for administrator permission once. Untick and Apply to turn a service back on.",
            "Các dịch vụ nền Windows có thể tắt để tiết kiệm RAM và CPU. Đánh dấu dịch vụ và nhấn Áp dụng (cần quyền Administrator một lần). Bỏ đánh dấu và Áp dụng để bật lại."),
        ["DebloatSection"] = ("Windows debloat", "Tinh gọn Windows (Debloat)"),
        ["DebloatHint"] = ("Privacy and bloat tweaks. Each one can be switched back off. Nothing here is applied until you tick it and press Apply; some need a restart or sign-out to take full effect.",
            "Các tinh chỉnh quyền riêng tư và giảm phần mềm thừa. Đều có thể hoàn tác. Chỉ áp dụng khi bạn đánh dấu và nhấn Áp dụng."),
        ["Apply"] = ("Apply", "Áp dụng"),
        ["NothingToChange"] = ("Nothing to change.", "Không có thay đổi nào."),
        ["Done"] = ("Done.", "Hoàn tất."),
        ["WaitingAdmin"] = ("Waiting for administrator permission…", "Đang chờ cấp quyền quản trị viên…"),
        ["AppliedRestart"] = ("Done. Some changes need a restart or sign-out.", "Hoàn tất. Một số thay đổi cần khởi động lại hoặc đăng xuất."),
        ["CancelledAdmin"] = ("Cancelled. Administrator changes were not applied.", "Đã hủy. Các thay đổi cần quyền quản trị chưa được áp dụng."),

        // Settings Support & About
        ["SupportSection"] = ("Support KuryUI", "Ủng hộ KuryUI"),
        ["SupportOpenSource"] = ("KuryUI is free and open source", "KuryUI miễn phí và mã nguồn mở"),
        ["SupportDesc"] = ("It is built in spare time, with no ads and no tracking. If KuryUI makes your desktop nicer, you can help keep it going with a contribution. Every bit helps with development and new features.",
            "Dự án được xây dựng phi lợi nhuận, không quảng cáo và không theo dõi. Nếu KuryUI giúp trải nghiệm Windows dễ chịu hơn, bạn có thể đóng góp để hỗ trợ phát triển tính năng mới."),
        ["PayWithBank"] = ("Pay via Bank", "Thanh toán qua Bank"),
        ["BankDesc"] = ("Scan the VietQR code with any banking app and choose your own amount.", "Quét mã VietQR bằng ứng dụng ngân hàng bất kỳ và nhập số tiền tùy chọn."),
        ["BankAccountLabel"] = ("Account No.", "STK"),
        ["PayWithUpi"] = ("Pay with UPI (Original Creator)", "Thanh toán qua UPI (Tác giả gốc)"),
        ["UpiDesc"] = ("Scan the code with any UPI app (Google Pay, PhonePe, Paytm, BHIM) to support Guru Swarupa.", "Quét mã bằng ứng dụng UPI bất kỳ để ủng hộ tác giả gốc Guru Swarupa."),
        ["CopyUpiId"] = ("Copy UPI ID", "Sao chép UPI ID"),
        ["Copied"] = ("Copied", "Đã sao chép"),
        ["CouldNotCopy"] = ("Couldn't copy", "Không thể sao chép"),
        ["OtherWaysToHelp"] = ("Other ways to help", "Các cách đóng góp khác"),
        ["OtherWaysDesc"] = ("Money isn't the only way. A star, a bug report or a pull request helps just as much.", "Bạn cũng có thể tặng sao trên GitHub, báo lỗi hoặc đóng góp mã nguồn."),
        ["StarOnGitHub"] = ("Star on GitHub", "Tặng sao trên GitHub"),
        ["ReportBug"] = ("Report a Bug or Suggest an Idea", "Báo lỗi hoặc góp ý tính năng"),
        ["ContributeCode"] = ("Contribute Code", "Đóng góp mã nguồn"),
        ["Contributors"] = ("Contributors", "Người đóng góp"),
        ["ContributorsThanks"] = ("Thank you to everyone who has helped build KuryUI.", "Cảm ơn tất cả mọi người đã góp sức xây dựng KuryUI."),
        ["SeeEveryone"] = ("See Everyone on GitHub", "Xem tất cả trên GitHub"),
        ["Loading"] = ("Loading…", "Đang tải…"),
        ["AboutSection"] = ("About KuryUI", "Giới thiệu KuryUI"),
        ["AboutDesc"] = ("The best of Mac, Linux and Windows on your Windows PC: a menu bar, Dock, search and Control Center from the Mac, and shortcuts and a shell from Linux. KuryUI runs alongside File Explorer and never modifies system files.",
            "Kết hợp tinh hoa của Mac, Linux và Windows ngay trên PC của bạn: thanh menu, Dock, tìm kiếm, Control Center kiểu Mac cùng phím tắt và Terminal kiểu Linux. KuryUI chạy song song với Explorer và không chỉnh sửa tệp hệ thống."),
        ["CheckForUpdates"] = ("Check for Updates", "Kiểm tra cập nhật"),
        ["Checking"] = ("Checking…", "Đang kiểm tra…"),
        ["AutoCheckUpdates"] = ("Check for updates automatically and offer to install them", "Tự động kiểm tra và thông báo cập nhật"),
        ["AutoCheckHint"] = ("KuryUI checks kuryhuynh/KuryUI releases on GitHub a few times a day. Updating keeps your settings and restarts KuryUI on the new version.",
            "KuryUI kiểm tra bản phát hành mới trên GitHub (kuryhuynh/KuryUI) vài lần mỗi ngày. Cập nhật giữ nguyên cài đặt và tự khởi động lại."),
        ["ShowWelcomeTour"] = ("Show Welcome Tour", "Xem hướng dẫn chào mừng"),
        ["OpenSettingsFolder"] = ("Open Settings Folder", "Mở thư mục cài đặt"),
        ["PrivacyPolicy"] = ("Privacy Policy", "Chính sách riêng tư"),
        ["QuitKuryUI"] = ("Quit KuryUI", "Thoát KuryUI"),
        ["MoreApps"] = ("More apps by Guru Swarupa", "Ứng dụng khác của Guru Swarupa"),
        ["MoreAppsDesc"] = ("Other free and open source apps from the same developer.", "Các ứng dụng mã nguồn mở miễn phí khác từ cùng tác giả."),

        // Control Center
        ["CC_WifiTip"] = ("Click to turn Wi‑Fi on or off · right-click to choose a network", "Nhấp để bật/tắt Wi‑Fi · nhấp phải để chọn mạng"),
        ["CC_BtTip"] = ("Click to turn Bluetooth on or off · right-click to choose a device", "Nhấp để bật/tắt Bluetooth · nhấp phải để chọn thiết bị"),
        ["CC_StageManager"] = ("Stage\nManager", "Stage\nManager"),
        ["CC_ScreenMirroring"] = ("Screen\nMirroring", "Phản chiếu\nmàn hình"),
        ["CC_Display"] = ("Display", "Màn hình"),
        ["CC_DarkMode"] = ("Dark Mode", "Chế độ tối"),
        ["CC_Sound"] = ("Sound", "Âm thanh"),
        ["CC_Mute"] = ("Mute", "Tắt tiếng"),
        ["CC_NotPlaying"] = ("Not Playing", "Không phát nhạc"),

        // Menu Bar
        ["MB_BackgroundApps"] = ("Background apps", "Ứng dụng chạy nền"),
        ["MB_ClipboardHistory"] = ("Clipboard history", "Lịch sử bảng nhớ tạm"),
        ["MB_Search"] = ("Search (launcher)", "Tìm kiếm nhanh"),
        ["MB_ControlCenter"] = ("Control Center", "Trung tâm điều khiển"),
        ["MB_Desktop"] = ("Desktop", "Màn hình nền"),
        ["MB_File"] = ("File", "Tệp"),
        ["MB_Edit"] = ("Edit", "Sửa"),
        ["MB_View"] = ("View", "Xem"),
        ["MB_Window"] = ("Window", "Cửa sổ"),
        ["MB_Help"] = ("Help", "Trợ giúp"),

        // Launcher
        ["LauncherPlaceholder"] = ("Search apps, files, settings…", "Tìm ứng dụng, tệp, cài đặt…"),
        ["LauncherFooter"] = ("↑↓ to navigate   ↵ to open   Ctrl+↵ show in File Explorer   Esc to close", "↑↓ để chọn   ↵ để mở   Ctrl+↵ mở thư mục chứa   Esc để đóng"),
        ["AllAppsPlaceholder"] = ("Search", "Tìm kiếm"),
        ["NoResults"] = ("No Results", "Không có kết quả"),

        // Settings Dock App Icons (v1.5.5)
        ["GroupAppIcons"] = ("APP ICONS", "BIỂU TƯỢNG ỨNG DỤNG"),
        ["IconStyleLabel"] = ("Icon style", "Kiểu biểu tượng"),
        ["IconStyleHint"] = ("Big Sur puts each app icon on a soft rounded tile. WhiteSur uses the free, open-source WhiteSur icon theme for apps that have a match; the others get a Big Sur tile. To change one app, right-click it in All Apps or the Dock and choose Icon.",
            "Big Sur đặt mỗi biểu tượng trên nền vuông bo tròn kiểu macOS. WhiteSur dùng bộ biểu tượng mã nguồn mở WhiteSur cho các ứng dụng khớp tên; ứng dụng chưa có sẽ dùng nền Big Sur. Để đổi riêng từng ứng dụng, nhấp chuột phải trong Tất cả ứng dụng hoặc Dock và chọn Biểu tượng."),
        ["MacIconsEnabled"] = ("Pick real macOS icons by hand (macOSicons.com)", "Tự chọn biểu tượng macOS thủ công (macOSicons.com)"),
        ["MacIconsHint"] = ("Get a free API key at macosicons.com (50 searches a month) and paste it here. Then right-click an app in All Apps or the Dock, choose Icon, then macOS Icon…. A picked icon always wins over the style above. Only icons you pick are saved, on this PC. Icons belong to their artists and are for personal use.",
            "Lấy khóa API miễn phí tại macosicons.com (50 lượt tìm/tháng) rồi dán vào đây. Sau đó nhấp phải vào ứng dụng trong Tất cả ứng dụng hoặc Dock → Biểu tượng → Biểu tượng macOS…. Ảnh đã chọn luôn được ưu tiên và chỉ lưu cục bộ trên máy bạn cho mục đích cá nhân."),
        ["GetAKey"] = ("Get a Key", "Lấy khóa API"),
        ["ResetAllIcons"] = ("Reset All Icons to the Apps' Own", "Đặt lại toàn bộ về biểu tượng gốc"),
    };
}
