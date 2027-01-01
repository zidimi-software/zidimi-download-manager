# Đặc trưng style Table / ListView / DataGridView

Bộ nguyên tắc dùng chung cho mọi project giao diện desktop/WPF. Tài liệu chỉ mô tả cấu trúc, kích thước, hành vi và cách tổ chức cột; không quy định màu cụ thể. Màu sắc luôn lấy từ theme hoặc token của từng project, control không hardcode mã màu.

## 1. Nguyên tắc chung

- **Phẳng và tối giản.** Bảng và danh sách dùng đường kẻ ngang để phân tách, không kẻ dọc giữa các cột, không dùng nền xen kẽ (zebra) làm mặc định.
- **Header nhẹ hơn dữ liệu.** Header nhỏ, gọn, chữ hơi đậm và dùng màu chữ phụ; không viết hoa toàn bộ, không giãn chữ. Header chỉ có đường kẻ dưới.
- **Dòng dữ liệu gọn và đồng nhất.** Chiều cao cố định, chữ một dòng, tên dài thì cắt bằng dấu ba chấm kèm tooltip. Không tự tăng chiều cao dòng khi nội dung dài.
- **Canh chỉnh theo kiểu dữ liệu.** Tên, mô tả, đường dẫn canh trái. Số, dung lượng, tốc độ, thời gian, ngày tháng canh phải và dùng số có bề rộng cố định (tabular) nếu có.
- **Trạng thái không phụ thuộc vào màu.** Mọi trạng thái luôn có chữ hoặc biểu tượng đi kèm màu; người dùng vẫn hiểu khi không phân biệt được màu.
- **Bảng chính tràn viền, bảng phụ có khung.** Bảng chính chiếm toàn bộ vùng nội dung, không viền ngoài. Bảng đặt trong dialog/tab/thẻ được bọc trong khung bo góc.
- **Tràn chiều ngang thì có thanh cuộn ngang.** Khi tổng chiều rộng các cột vượt quá chiều rộng bảng (do resize, thêm cột, thu hẹp cửa sổ hoặc DPI lớn), bảng phải hiện thanh cuộn ngang và cho cuộn xem phần còn lại. Không cắt mất cột, không ép cột xuống dưới mức tối thiểu để tránh thanh cuộn. Header phải cuộn ngang cùng dữ liệu để cột và tiêu đề luôn thẳng hàng.
- **Cuộn ngang bằng chuột và touchpad.** Bảng và danh sách phải cho cuộn ngang bằng chuột/touchpad, không chỉ cuộn dọc: giữ Shift và lăn con lăn dọc, nghiêng con lăn ngang (nếu chuột có), hoặc vuốt ngang trên touchpad. Thao tác cuộn ngang chỉ tác động lên vùng cuộn bên trong control đang trỏ chuột, không làm cuộn trang hoặc cửa sổ bên ngoài.
- **Tương tác nhẹ.** Hover và selected chỉ đổi nền hoặc độ đậm nhẹ, không đổi chữ sang màu tương phản mạnh, không thêm viền nhấn quanh dòng. Focus phải nhìn thấy được và không chỉ dựa vào màu.
- **Dùng token của project.** Khoảng cách, bo góc, cỡ chữ, màu nền, màu chữ, màu trạng thái đều lấy từ theme/token. Không viết giá trị màu trực tiếp trong control.
- **Có trạng thái rỗng, đang tải và lỗi.** Không để bảng trống không thông báo; khi đang tải hiển thị placeholder hoặc tiến trình, khi lỗi hiển thị lý do và cách xử lý tiếp.

## 2. Kích thước và typography mặc định

Các giá trị dưới đây là mốc tham chiếu, có thể điều chỉnh nhẹ theo mật độ của từng sản phẩm nhưng phải giữ nhất quán trong toàn bộ ứng dụng.

| Thành phần | Kích thước | Ghi chú |
| --- | --- | --- |
| Header bảng chính | cao 28 | Chữ 11.5 SemiBold, màu chữ phụ, viền dưới 1px |
| Header bảng trong khung | cao 30 | Cùng kiểu chữ với header bảng chính |
| Dòng dữ liệu | cao 34 | Chữ 12, một dòng, cắt bằng ellipsis |
| Khung bảng phụ | viền 1px, bo góc 8 | Padding ngang 12 |
| Ô nhập trong bảng | cao 26-32 | Chỉ dùng khi bật chỉnh sửa trực tiếp |
| Checkbox trong bảng | 16x16 | Cột checkbox rộng 16-26, cách cột tên 10-12 |
| Badge loại tệp | 32x36, bo góc 4 | Chữ 9 Bold, căn giữa hoặc căn đáy |
| Thanh tiến độ trong dòng | cao 6, rộng 52, bo tròn | Cách nhãn trạng thái 6px |
| Mục danh sách điều hướng | cao 26-30 | Bo góc 4-6, padding ngang 8 |
| Mục menu / hàng chờ | cao 30 | Padding ngang 10, bo góc 4 |
| Khoảng cách cột bảng chính | khe 10-12 | Cột tên co giãn, cột số cố định |
| Sticky header | bật khi danh sách cuộn dài | Header luôn nằm trên cùng |

Quy tắc chữ: tên cột và nội dung dùng cùng hệ font của ứng dụng; số liệu canh phải; không xuống dòng trong ô dữ liệu; nhãn cột lấy từ tài nguyên bản địa hoá, không hardcode.

## 3. Bảng / DataGrid

### 3.1. Cấu trúc dòng và cột

- Cột đầu tiên thường là cột nhận diện (tên tệp, tên mục) và co giãn theo chiều rộng còn lại.
- Các cột số liệu, thời gian, ngày tháng có chiều rộng cố định hoặc tỉ lệ ổn định; căn phải cả header lẫn dữ liệu.
- Cột trạng thái gồm thanh tiến độ và nhãn chữ (hoặc chỉ nhãn chữ nếu không có tiến độ).
- Cột checkbox hoặc cột hành động (menu, xoá) nằm cố định ở đầu hoặc cuối, không cho kéo thay đổi kích thước.
- Cột cuối nên có khoảng đệm để thanh cuộn dọc không che dữ liệu.
- Chọn dòng theo toàn bộ hàng (full-row selection); mặc định chọn một dòng. Nếu cần chọn nhiều, dùng checkbox hoặc Ctrl/Shift và có thanh hành động theo số dòng đã chọn.

### 3.2. Chỉnh sửa kích thước cột (resize)

- **Bật cho người dùng:** cho phép kéo đường phân cách giữa hai header để đổi chiều rộng cột. Con trỏ đổi thành biểu tượng kéo ngang khi rê lên đường phân cách.
- **Giới hạn:** mỗi cột có `MinWidth` (thường 44-60px, riêng cột tên tối thiểu 120-140px). Không cho kéo cột nhỏ hơn mức đọc được hoặc rộng đến mức đẩy hết cột khác.
- **Cột co giãn:** cột tên dùng chế độ `*` để tự lấp đầy phần còn lại. Khi người dùng kéo cột tên, chuyển cột đó sang chiều rộng cố định và giữ cột khác ổn định; nên có nút hoặc thao tác đặt lại chiều rộng mặc định.
- **Double-click đường phân cách:** tự động vừa với nội dung dài nhất của cột (auto-fit), có giới hạn trên để tránh cột quá dài.
- **Không resize chiều cao dòng.** Chiều cao dòng do giao diện quy định, người dùng không kéo thay đổi.
- **Lưu trạng thái:** lưu chiều rộng cột theo người dùng hoặc theo từng màn hình; khi mở lại phải khôi phục. Nếu dữ liệu hoặc danh sách cột thay đổi, giá trị không hợp lệ thì tự quay về mặc định.
- **Hiển thị trong lúc kéo:** không lag, không làm nhảy bố cục ngoài bảng; các cột bên phải dịch chuyển mượt. Chỉ hiện thanh cuộn ngang khi tổng chiều rộng cột thực sự vượt quá chiều rộng khả dụng của bảng; khi thu hẹp lại mà vừa đủ thì thanh cuộn tự ẩn.
- **Tràn chiều ngang:** cho phép kéo cột rộng hơn bảng. Nếu tổng chiều rộng các cột lớn hơn chiều rộng vùng hiển thị, bật thanh cuộn ngang thay vì ép cột hoặc cắt nội dung. Thanh cuộn ngang dùng chung hàng cuộn với dữ liệu, header cuộn đồng bộ với các dòng. Vùng cuộn phải chừa chỗ cho thanh cuộn dọc để thanh cuộn ngang không đè lên cột cuối.
- **Cuộn ngang bằng chuột/touchpad:** ngoài thanh cuộn ngang và kéo thanh cuộn, hỗ trợ 3 thao tác: (1) giữ Shift + lăn con lăn dọc để cuộn ngang, (2) nghiêng con lăn ngang của chuột, (3) vuốt ngang 2 ngón trên touchpad. Mỗi nấc con lăn cuộn khoảng 48px, tỉ lệ theo delta để touchpad cuộn mượt. Khi không còn nội dung để cuộn ngang (`ScrollableWidth` = 0) thì thao tác không làm gì và không chặn cuộn dọc. Trong WPF, `ScrollViewer` không tự xử lý `WM_MOUSEHWHEEL`, nên phải bắt sự kiện ở tầng control: dùng attached behavior `b:HorizontalScroll.IsEnabled="True"` (file `Behaviors/HorizontalScroll.cs`) gắn cho `ZidimiDataGrid`/`ZidimiListView` có bật cuộn ngang (header cuộn cùng dữ liệu); behavior tìm `ScrollViewer` bên trong, bắt `PreviewMouseWheel` khi giữ Shift và hook `WM_MOUSEHWHEEL` qua `HwndSource` khi con trỏ đang ở trên control. Không gắn behavior cho danh sách đang tắt thanh cuộn ngang (`HorizontalScrollBarVisibility="Disabled"`).
- **Bàn phím và trợ năng:** cho phép điều chỉnh độ rộng bằng bàn phím nếu nền tảng hỗ trợ; thông báo kích thước hiện tại cho trình đọc màn hình khi cần.

### 3.3. Thay đổi thứ tự cột (reorder)

- **Bật kéo thả header:** người dùng giữ và kéo header sang vị trí mới. Hiển thị đường chỉ báo vị trí sẽ thả (insertion indicator) rõ ràng trong lúc kéo.
- **Cột cố định:** cột checkbox, cột đánh số thứ tự hoặc cột hành động không được kéo; khóa chúng ở đầu hoặc cuối.
- **Dữ liệu đi theo cột:** thứ tự cột chỉ thay đổi cách hiển thị; binding dữ liệu phải theo khoá cột, không theo chỉ số cột. Header, căn chỉnh, định dạng và filter đi cùng cột khi di chuyển.
- **Lưu trạng thái:** lưu thứ tự cột theo người dùng; khi bổ sung cột mới trong phiên bản sau thì chèn cột mới vào vị trí mặc định hợp lý thay vì làm hỏng thứ tự cũ.
- **Không kéo khi đang resize hoặc đang chọn văn bản:** phân biệt rõ vùng kéo header và vùng kéo đường phân cách; tránh xung đột thao tác.
- **Cột ghim (nếu có):** nếu hỗ trợ ghim cột, cột ghim nằm cố định bên trái và không bị cuộn ngang; cho phép bỏ ghim.

### 3.4. Sắp xếp (sort)

- Cho phép click header để sắp xếp tăng dần, click lần nữa để giảm dần, có biểu tượng mũi tên trên cột đang sắp xếp.
- Mặc định sắp xếp một cột; nếu hỗ trợ nhiều cột thì dùng Shift+click và hiển thị thứ tự ưu tiên.
- Sắp xếp không được làm mất trạng thái chọn dòng nếu dòng vẫn còn trong danh sách; giữ vị trí cuộn hợp lý.
- Nếu dữ liệu đang tải theo luồng hoặc thay đổi liên tục, có thể tắt sort trên cột đó hoặc chỉ sort phần dữ liệu đã tải; phải thể hiện rõ trạng thái.
- Lưu cột và hướng sắp xếp gần nhất theo màn hình nếu phù hợp; luôn có cách quay về thứ tự mặc định.
- Nếu header vừa kéo để reorder vừa click để sort, cần phân biệt click thường và kéo: chỉ sort khi không có thao tác kéo.

### 3.5. Ẩn / hiện cột và đặt lại

- Cung cấp menu chuột phải trên header hoặc nút "Chọn cột" để bật/tắt cột.
- Luôn giữ lại tối thiểu một cột dữ liệu; cột nhận diện chính không nên cho ẩn hoặc chỉ cho ẩn khi có cảnh báo.
- Lưu danh sách cột đang hiển thị. Khi có cột mới, cột mới hiển thị theo mặc định nếu người dùng chưa từng tuỳ chỉnh.
- Có hành động "Đặt lại cột" để đưa toàn bộ chiều rộng, thứ tự, ẩn/hiện và sắp xếp về mặc định.
- Cột ẩn không tham gia tính toán auto-fit, không chiếm chiều rộng, không xuất hiện khi export nếu export chỉ dành cho cột hiển thị.

### 3.6. Chỉnh sửa trực tiếp và thao tác dòng

- Chỉ bật chỉnh sửa trực tiếp cho các cột thực sự cần nhập (ví dụ ghi chú, ưu tiên). Khi không ở chế độ sửa, toàn bộ bảng chỉ đọc.
- Ô đang sửa dùng đúng chiều cao dòng, viền focus rõ ràng, Enter để xác nhận, Esc để huỷ.
- Click chuột phải vào dòng mở menu ngữ cảnh; menu chỉ hiển thị hành động hợp lệ với trạng thái dòng đó.
- Hành động nguy hiểm (xoá, xoá vĩnh viễn) nên được phân biệt bằng màu trạng thái nguy hiểm của theme hoặc xác nhận lại.
- Hỗ trợ bàn phím: phím mũi tên di chuyển dòng, Space chọn/bỏ chọn, Delete xoá, Enter mở chi tiết, phím menu mở ngữ cảnh.

## 4. ListView và danh sách

- Dùng cho danh sách một chiều, danh sách kiểm tra, danh sách card hoặc điều hướng, không dùng thay bảng nhiều cột có header.
- Danh sách có nội dung rộng hơn khung phải cho cuộn ngang: đặt `ScrollViewer.HorizontalScrollBarVisibility="Auto"` (mặc định `ZidimiListView` của SDK là `Disabled`) và gắn `b:HorizontalScroll.IsEnabled="True"` để cuộn ngang bằng Shift + con lăn, nghiêng con lăn hoặc vuốt ngang touchpad. Chỉ gắn behavior khi hàng tiêu đề (nếu có) cuộn ngang đồng bộ với dữ liệu, ví dụ header nằm trong `DataGrid` hoặc danh sách không có header riêng.
- Danh sách có hàng tiêu đề riêng đặt ngoài control (như danh sách tệp trong Schedule và Torrent) thì giữ `ScrollViewer.HorizontalScrollBarVisibility="Disabled"`, cắt tên dài bằng ellipsis và **không** gắn `b:HorizontalScroll.IsEnabled`, vì cuộn ngang sẽ làm dữ liệu lệch khỏi tiêu đề. Muốn bật cuộn ngang cho loại danh sách này thì phải đưa header vào cùng vùng cuộn trước.
- Mỗi mục là một hàng cao 26-34 tuỳ loại: điều hướng gọn hơn, danh sách nội dung cao hơn. Hover và selected đổi nền nhẹ; selected có thể đậm chữ hơn.
- Danh sách card/khung có bo góc từng mục, khoảng cách nhỏ giữa các mục; danh sách phẳng dùng đường kẻ ngang giữa các mục.
- Danh sách kiểm tra: checkbox bên trái, tên co giãn, thông tin phụ (loại, dung lượng) bên phải và nhỏ hơn; không cần cột cố định nhưng phải thẳng hàng giữa header và dòng nếu có header.
- Chọn một hoặc nhiều mục theo nghiệp vụ; nếu nhiều thì có hành động theo nhóm và tổng kết số mục đang chọn.
- Hỗ trợ virtualization cho danh sách dài; không tạo toàn bộ phần tử giao diện nếu hàng nghìn mục.
- Cho phép kéo sắp xếp lại mục nếu nghiệp vụ cần thứ tự ưu tiên (hàng đợi) và hiển thị chỉ báo vị trí thả.
- Danh sách tìm kiếm/lọc phải có trạng thái "không có kết quả" kèm gợi ý xoá bộ lọc hoặc thêm mục mới.

## 5. Trạng thái, phản hồi và hiệu năng

- Hover, selected, focus, disabled phải phân biệt được bằng hình khối/độ đậm, không chỉ bằng màu.
- Mục bị vô hiệu hoá giảm độ nổi (ví dụ opacity 0.4-0.5) và không phản hồi hover/click.
- Thanh tiến độ trong bảng dùng kích thước cố định trong dòng; màu fill theo trạng thái của theme, luôn có nhãn trạng thái bên cạnh.
- Không dùng hiệu ứng chuyển động dài; hover/selection chuyển nhanh (khoảng 120ms) và tôn trọng cài đặt giảm chuyển động của hệ thống.
- Với bảng lớn, ưu tiên virtualization, hạn chế tạo control trong mỗi ô, không đo lại toàn bộ bảng mỗi lần cập nhật một dòng.
- Cập nhật dữ liệu liên tục chỉ làm mới các ô thay đổi, không làm mất selection, focus hoặc vị trí cuộn.
- Khi dữ liệu rỗng, hiển thị thông điệp ở giữa vùng bảng kèm hành động chính nếu có; không ẩn hoàn toàn cả bảng khi cần giữ header.

## 6. Bố cục và tích hợp với theme

- Bảng trong dialog hoặc tab dùng khung có viền 1px, bo góc 8px, padding ngang 12px; bảng ở màn hình chính không viền ngoài.
- Khoảng cách, bo góc, cỡ chữ và màu lấy từ token của project; control dùng style kế thừa từ control gốc của SDK/theme, chỉ ghi đè kích thước và hành vi thật cần thiết.
- Nếu project dùng nhiều theme (sáng/tối/theo hệ thống), kiểm tra bảng ở tất cả theme; không hardcode giá trị của một theme cụ thể.
- Với WPF có thể dùng `DataGrid`/`ListView` chuẩn hoặc control bọc như `ZidimiDataGrid`/`ZidimiListView`; với WinForms là `DataGridView`/`ListView`. Các nguyên tắc kích thước, căn chỉnh, trạng thái và thao tác cột ở trên áp dụng cho mọi nền tảng.
- Mỗi project nên có một bộ style dùng chung cho bảng/danh sách thay vì đặt thuộc tính riêng lẻ ở từng màn hình.

## 7. Checklist triển khai

1. Header 28-30px, chữ 11.5 SemiBold, chỉ kẻ dưới; dòng 34px, chữ 12px, kẻ dưới; không kẻ dọc, không zebra.
2. Cột tên co giãn (`*` hoặc min-width hợp lý); cột số/ngày có bề rộng cố định và canh phải; cột trạng thái có chữ đi kèm màu.
3. Resize cột: kéo được đường phân cách, có min-width, double-click auto-fit, không resize chiều cao dòng, lưu chiều rộng. Khi tổng chiều rộng cột vượt chiều rộng bảng phải hiện thanh cuộn ngang (`HorizontalScrollBarVisibility=Auto` với WPF, `ScrollBars=Both` hoặc tự động với WinForms), header cuộn ngang đồng bộ với dữ liệu, không cắt cột và không ép cột dưới `MinWidth`. Cuộn ngang được bằng chuột/touchpad: Shift + con lăn dọc, nghiêng con lăn ngang và vuốt ngang touchpad (WPF gắn `b:HorizontalScroll.IsEnabled="True"` cho DataGrid/ListView).
4. Reorder cột: kéo thả header có chỉ báo vị trí, khóa cột checkbox/hành động, binding theo khoá cột, lưu thứ tự.
5. Sort: click header đổi hướng, có chỉ báo, không xung đột với reorder, lưu hoặc reset được.
6. Ẩn/hiện cột: có menu chọn cột, giữ tối thiểu một cột, lưu trạng thái, có "Đặt lại cột".
7. Chọn dòng, hover, focus, disabled, menu ngữ cảnh và thao tác bàn phím hoạt động đúng; item bị vô hiệu hoá không phản hồi.
8. Có trạng thái rỗng, đang tải, lỗi; dữ liệu dài cắt ellipsis và có tooltip.
9. Chạy tốt với danh sách lớn (virtualization), cập nhật liên tục không mất selection hoặc vị trí cuộn.
10. Kiểm tra cả theme sáng/tối, ngôn ngữ có nhãn dài, DPI khác nhau và kích thước cửa sổ tối thiểu.
