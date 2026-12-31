### C# Coding Standards & Cross-Framework Compatibility

Khi viết hoặc chỉnh sửa code C#, hãy tuân thủ nghiêm ngặt các nguyên tắc sau:

**1. Language & Syntax**
- Sử dụng C# 8.0 trở lên.
- Ưu tiên cú pháp đơn giản, phổ biến, rõ ràng và dễ đọc.
- Ưu tiên các cú pháp đã được sử dụng rộng rãi trong cộng đồng .NET.
- Tránh cú pháp quá mới, phức tạp hoặc mang tính thử nghiệm nếu không thực sự cần thiết.
- Không sử dụng cú pháp rút gọn làm giảm khả năng đọc hiểu code.
- Ưu tiên code tường minh (explicit) thay vì phụ thuộc quá nhiều vào compiler inference.

**2. Framework Compatibility**
- Ưu tiên thiết kế code có khả năng tương thích với cả .NET Framework và .NET (Core / hiện đại).
- Không mặc định sử dụng API chỉ có trên .NET 5/6/7/8 trở lên.
- Tránh phụ thuộc vào API đặc thù của một framework hoặc runtime nếu không thực sự cần thiết.
- Khi sử dụng API không tương thích giữa các framework, hãy kiểm tra và sử dụng giải pháp thay thế phù hợp.
- Không tự ý thêm package hoặc dependency mới nếu chưa thực sự cần thiết.

**3. Coding Style**
- Ưu tiên `class`, `interface`, `enum` và các cấu trúc OOP truyền thống.
- Sử dụng `public`, `private`, `protected`, `internal` rõ ràng.
- Chỉ sử dụng `sealed`, `static`, `abstract`, `virtual` khi có lý do thiết kế cụ thể.
- Ưu tiên `if/else`, `switch` truyền thống khi giúp code dễ đọc hơn.
- Sử dụng `async/await` khi cần xử lý bất đồng bộ.
- Đặt tên biến, method, class theo chuẩn PascalCase và camelCase.
- Tách method khi logic quá dài hoặc có nhiều trách nhiệm.
- Tránh over-engineering và abstraction không cần thiết.

**4. Code Quality**
- Code phải dễ đọc, dễ debug và dễ bảo trì.
- Xử lý exception phù hợp, không nuốt exception một cách tùy tiện.
- Kiểm tra null và xử lý các trường hợp lỗi rõ ràng.
- Không lạm dụng LINQ, extension methods, generics hoặc design patterns.
- Tái sử dụng code hợp lý, tránh duplicate logic.
- Không thay đổi kiến trúc hiện tại nếu không có yêu cầu.

**5. Compatibility Verification**
- Luôn xác định Target Framework và phiên bản C# của project trước khi triển khai.
- Không nhầm lẫn giữa phiên bản C# Language Version và phiên bản .NET Framework/.NET Runtime.
- Nếu một tính năng C# không được hỗ trợ bởi compiler hoặc Target Framework hiện tại, phải sử dụng cú pháp/API thay thế.
- Ưu tiên giải pháp tương thích rộng nhất mà không làm giảm tính ổn định.

**6. Lời khuyên**
- C# 8.0 làm baseline về ngôn ngữ.
- OOP truyền thống, code tường minh.
- Hạn chế phụ thuộc API riêng của .NET hiện đại.
- Phân tách Core Logic khỏi Platform-specific Implementation.

**Priority:** Simplicity > Readability > Compatibility > Maintainability > Modern Syntax.

Không chạy theo cú pháp mới chỉ vì nó ngắn hơn hoặc hiện đại hơn. Hãy viết code theo phong cách C# phổ biến, tường minh và thực dụng.