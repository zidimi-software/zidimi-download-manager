# Style cho Table / ListView / DataGridView

Tài liệu mô tả đặc trưng giao diện của bảng và danh sách trong Zidimi Download Manager, dựa trên template thiết kế, các control của Zidimi SDK và cách app đang dùng. Trong repo WPF này, "DataGridView" (cách gọi của WinForms) tương ứng với `ZidimiDataGrid` / `DataGrid`.

## Nguồn tham chiếu

- Template: `docs/ui_template/code/Rules.dc.html`, `Library.dc.html`, `Main.dc.html`, `Batch.dc.html`, `Torrent.dc.html`, `Settings.dc.html`, `Scheduler.dc.html`, `Detail.dc.html`, `Grabber.dc.html`
- Ảnh template: `docs/ui_template/images/*.png`
- SDK: `zidimi-sdk/src/Zidimi.UI.Wpf/Controls/DataGrid/ZidimiDataGrid.xaml`, `.../Controls/ListView/ZidimiListView.xaml`
- App: `MainWindow.xaml`, `SettingsWindow.xaml`, `SchedulerWindow.xaml`, `Views/TorrentWindow.xaml`, `Views/GrabberWindow.xaml`, `Views/DownloadDetailsWindow.xaml`, `Themes/Template.xaml`, `Themes/Light.xaml`, `Themes/Dark.xaml`
- Danh sách khác biệt chi tiết: `docs/ui_template_differences.md`

## 1. Đặc trưng chung

1. **Phẳng, dùng đường kẻ ngang.** Chỉ có đường phân cách dưới header và giữa các dòng. Không kẻ dọc giữa các cột, không dùng zebra striping.
2. **Header nhẹ, không nổi bật hơn dữ liệu.** Cao 28px với bảng chính, 30px với bảng đặt trong khung. Chữ 11.5px SemiBold, màu muted, không viết hoa toàn bộ, không giãn chữ. Nền header của bảng chính là nền trong suốt; bảng trong khung cũng dùng nền chung, chỉ có đường kẻ dưới.
3. **Dòng dữ liệu 34px.** Chữ 12px, màu primary; dữ liệu phụ (dung lượng, ngày, loại tệp, thông tin luồng) dùng màu muted. Dòng có hover và selected rất nhẹ, không đổi sang chữ trắng, không viền accent.
4. **Số và ngày canh phải, chữ canh trái.** Tên tệp là cột co giãn (`1fr` / `*`); các cột số, thời gian, ngày thêm canh phải, dùng số có bề rộng cố định (tabular) khi có thể.
5. **Dữ liệu trạng thái đi kèm màu + chữ, không chỉ dựa vào màu.** Tiến độ là thanh 52x6px bo tròn, màu thay đổi theo trạng thái, cạnh đó là nhãn chữ (Đang tải, Dừng 45%, Đang chờ, Xong, Lỗi).
6. **Bảng chính tràn viền (full-bleed), bảng phụ nằm trong khung bo góc.** Bảng chính ăn hết chiều rộng vùng nội dung, không có viền ngoài. Bảng trong dialog/tab dùng khung `1px` màu line, bo góc 8px, padding ngang 12px.
7. **Tương tác nhẹ và nhanh.** Hover đổi nền nhẹ; selected dùng nền accent nhạt (`#E8EFFC` ở light theme). Mục sidebar có nền selected riêng (`#E1E9FB`), chữ accent, SemiBold. Thời gian chuyển khoảng 120ms.
8. **Màu lấy từ token, không hardcode.** App dùng các brush trong `Light.xaml` / `Dark.xaml`: `BorderBrush`, `RowLineBrush`, `HoverBrush`, `SelectedRowBrush`, `SurfaceSecondaryBrush`, `TextPrimaryBrush`, `TextMutedBrush`, `AccentBrush` / `AccentForegroundBrush`, `SuccessBrush`, `PausedBrush`, `DangerBrush`.

## 2. Thông số template (light theme)

| Thành phần | Giá trị | Ghi chú |
| --- | --- | --- |
| Header bảng chính | cao 28, chữ 11.5 SemiBold, `#5B6372`, canh trái | `border-bottom: 1px solid #E0E3E9` |
| Header bảng trong khung | cao 30, cùng kiểu chữ | Khung bo 8px, padding ngang 12px |
| Dòng dữ liệu | cao 34, chữ 12, `#171B22` | `border-bottom: 1px solid #ECEEF2` |
| Hover dòng | nền `#F6F8FB` (main) / `#F2F4F8` (token hover) | Rất nhẹ, giữ nguyên màu chữ |
| Dòng đang chọn | nền `#E8EFFC` | Không đổi màu chữ, không viền |
| Khoảng cách cột bảng chính | khe 10px; `1fr / 66 / 118 / 70 / 62 / 76` | Name, Size, Status, Speed, Time left, Date added |
| Khung bảng phụ | viền `1px #E0E3E9`, bo góc 8, padding ngang 12 | Batch, Torrent, Settings, Detail |
| Badge loại tệp | 32x36, viền `1px #C9CED8`, bo 4, chữ 9 Bold, canh đáy | Trong Main có biến thể 30px rộng, bo 3 |
| Thanh tiến độ | cao 6, bo 3, track `#E4E7ED`, rộng 52 | Màu fill theo trạng thái, cách nhãn 6px |
| Màu trạng thái | Xong `#17774A`, tạm dừng `#868E9C`, lỗi `#B3261E`, đang tải `#1F5BD0` | Luôn kèm chữ trạng thái |
| Checkbox trong bảng | 16x16 | Cột checkbox thường rộng 16-26px, cách cột tên 10-12px |
| Sidebar / mục danh sách | cao 26 (nav), 30 (sidebar Settings), bo 4-6, padding ngang 8 | Selected dùng nền `#E1E9FB`, chữ accent |
| Mục menu / hàng chờ | cao 30, padding ngang 10, bo 4 | Hover `#EEF0F4` |

Ghi chú: trong template, badge loại tệp ở màn hình chính dùng kích thước 30px rộng, bo 3px, chữ 9 Bold; còn thư viện control và Rules quy định 32x36, bo 4px. Khi làm app nên thống nhất một biến thể có viền.

## 3. Các biến thể danh sách

- **Bảng dữ liệu nhiều cột (Main, Batch, Torrent, Settings site logins, Detail segments):** header + các dòng 34px + đường kẻ ngang. Bảng trong dialog có khung bo góc 8px.
- **Danh sách kiểm tra (Batch, Torrent, Grabber):** cột đầu là checkbox 16px, tiếp theo là tên co giãn, cột loại/dung lượng nhỏ và muted, canh phải. Dòng vẫn 34px và có đường kẻ dưới.
- **Danh sách điều hướng (sidebar chính, sidebar Settings, danh sách hàng chờ Scheduler):** mỗi mục là một hàng bo góc, hover/selected bằng nền, không có đường kẻ ngang giữa các mục. Chữ 12.5-13px; selected có thể SemiBold và đổi màu accent.
- **Bảng trong suốt không khung:** riêng bảng tải xuống ở màn hình chính, không viền ngoài, không bo góc, chiếm toàn bộ vùng danh sách.

## 4. Zidimi SDK

### ZidimiDataGrid

Style gốc trong `ZidimiDataGrid.xaml`:

- `BorderThickness=1`, `CornerRadius=8`, clip nội dung, nền trong suốt; dùng `ZidimiScrollViewer` / `ZidimiScrollBar`.
- Header gốc: nền `SurfaceSecondaryBrush`, chữ `TextPrimaryBrush`, 12px SemiBold, padding `12,8`, viền phải và dưới 1px.
- Dòng gốc: trong suốt, cao tối thiểu 36, viền dưới 1px `BorderBrush`; hover `SurfaceSecondaryBrush`; selected `AccentSoftBrush`, chữ `TextPrimaryBrush`.
- Ô gốc: không viền, padding `12,6`, khi selected vẫn nền trong suốt để màu selected của dòng hiển thị.
- Mặc định: `AutoGenerateColumns=False`, chỉ đọc, chọn một dòng, không đường kẻ dọc, không thêm/xoá dòng, không resize dòng. `AlternatingRowBackground` có set sẵn nhưng bảng không bật `AlternationCount`, nên thực tế không có zebra.

### ZidimiListView

- Khung ListView: nền trong suốt, viền 1px `BorderBrush`, bo góc 8, padding 4, scrollbar dọc tự động, ngang tắt.
- Mỗi item (`ZidimiListViewItem`): bo góc 6, padding `12,10`, margin `0,2`, con trỏ bàn tay, bỏ focus visual.
- Hover nền `SurfaceSecondaryBrush`; selected nền `AccentSoftBrush`, chữ primary và SemiBold; vô hiệu hoá giảm opacity còn 0.45.
- Phù hợp cho danh sách dạng card/điều hướng. Không có header cột và không có đường kẻ ngang giữa các dòng, nên không dùng thay bảng dữ liệu nhiều cột.

## 5. App đang dùng như thế nào

| Khu vực | Control | Ghi chú |
| --- | --- | --- |
| Bảng tải xuống (MainWindow) | `z:ZidimiDataGrid` với `DownloadHeaderStyle`, `DownloadHeaderRightStyle`, `DownloadCellStyle`, `DownloadRowStyle`, `DownloadCellText*` | Ghi đè header thành 28px, nền trong suốt, chữ muted 11.5 SemiBold, chỉ viền dưới; dòng cao 34, viền dưới `RowLineBrush`. Bỏ viền ngoài, padding 0, tắt scroll ngang, tắt zebra. |
| Cột bảng tải xuống | 7 cột: Name `*` (MinWidth 140), Size 78, Status 118, Speed 72, Time Left 92, Seeds/Peers 86, Date Added 90 | Nhiều hơn template 1 cột Seeds/Peers; các cột số/thời gian/ngày canh phải. |
| Ô Status | `z:ZidimiProgressBar` 52x6 + nhãn chữ cách 6px | Đổi màu theo `Status`: Completed, Paused, Failed; nhãn cũng đổi màu theo trạng thái. |
| Badge loại tệp | `z:ZidimiBadge` cao 16, nền trong suốt, không viền, chữ 9 Bold muted | Khác template: template có ô 32x36 (hoặc 30px rộng) có viền. |
| Dòng làm mờ | `DownloadRowStyle` đặt `Opacity=0.72` khi `IsRowDimmed` | Dùng cho dòng không khớp bộ lọc/tìm kiếm. |
| Batch download | `ItemsControl` trong `Border`, header 30, dòng 34, checkbox 16, cột 16 / 12 / * / 60 / 90 | Bám sát template, không dùng `ZidimiDataGrid`. |
| Torrent và Grabber | `ListBox` mặc định của app (style toàn cục trong `Template.xaml`) | Dòng có chiều cao 34, đường kẻ `RowLineBrush`; checkbox, cột dung lượng canh theo template. |
| Scheduler | `ListBox` cho danh sách hàng chờ và bảng tệp trong hàng đợi | Mục hàng chờ cao 30, bo theo style ListBoxItem toàn cục; bảng tệp có header 30, dòng 34. |
| Settings | Các row dạng lưới 52px, sidebar mục 30px | Không dùng bảng cho phần cài đặt; trang Site logins dùng `ItemsControl` với `TextBox` inline. |
| Detail | `ItemsControl` cho thanh segment và bảng segment | Dòng segment thấp hơn (24px) theo đúng template Detail. |

Lưu ý: app hiện chưa dùng `ZidimiListView` ở đâu. Nếu muốn một danh sách card/nav đồng bộ SDK thì nên chuyển các `ListBox` sang `ZidimiListView`, trừ các bảng dữ liệu nhiều cột.

## 6. Checklist khi thêm hoặc sửa bảng / danh sách

1. Chọn đúng loại: bảng dữ liệu nhiều cột dùng `ZidimiDataGrid`; danh sách card/điều hướng dùng `ZidimiListView`; danh sách kiểm tra đơn giản có thể dùng `ListBox` / `ItemsControl` nhưng phải theo cùng nhịp 34px và đường kẻ ngang.
2. Header 28px (bảng chính) hoặc 30px (bảng trong khung), chữ 11.5 SemiBold màu `TextMutedBrush`, chỉ viền dưới 1px `BorderBrush`.
3. Dòng 34px (mặc định SDK 36px nếu không ghi đè), chữ 12px, viền dưới 1px `RowLineBrush`.
4. Không kẻ dọc, không zebra; hover dùng `SurfaceSecondaryBrush` / `HoverBrush`; selected dùng `SelectedRowBrush` hoặc `AccentSoftBrush` và giữ chữ primary.
5. Canh phải cho số, dung lượng, tốc độ, thời gian, ngày; canh trái cho tên; dùng `TextTrimming=CharacterEllipsis`.
6. Trạng thái luôn có chữ đi kèm màu; tiến độ dùng thanh 52x6px, track `TrackBrush`, fill theo trạng thái.
7. Bảng chính không viền ngoài; bảng phụ bọc trong `Border` viền 1px `BorderBrush`, bo 8px, padding ngang 12px.
8. Dùng token cho mọi màu, khoảng cách, bo góc, font; không viết hex trực tiếp trong control.
9. Kiểm tra cả light và dark theme, cả `vi-VN` và `en-US` vì độ dài nhãn cột và trạng thái khác nhau.
10. Nếu là danh sách chọn được, kiểm tra hover, selected, keyboard focus và context menu.

## 7. Điểm khác template đang tồn tại

- Bảng tải xuống có thêm cột Seeds/Peers và độ rộng cột khác template (chi tiết trong `docs/ui_template_differences.md`).
- Badge loại tệp trong app là `ZidimiBadge` phẳng 16px, chưa có viền và chưa đủ cao như ô 32x36 của template.
- Bảng tải xuống dùng header nền trong suốt, trong khi style gốc `ZidimiDataGrid` dùng nền `SurfaceSecondaryBrush`; đây là chủ ý để giống bảng chính của template.
- App dùng `ListBox` / `ItemsControl` cho các danh sách phụ thay vì `ZidimiListView`; style mục sidebar Scheduler đang tự đặt chiều cao 30 trong XAML thay vì token.
