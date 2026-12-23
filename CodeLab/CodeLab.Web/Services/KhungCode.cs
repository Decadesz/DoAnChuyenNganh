namespace CodeLab.Web.Services;

public static class KhungCode
{
    public static string MacDinh(string ma) => ma.ToLowerInvariant() switch
    {
        "csharp" => """
            using System;

            class Program
            {
                static void Main()
                {
                    // Đọc dữ liệu theo đề bài.
                    // Viết phần xử lý và in kết quả tại đây.

                }
            }
            """,
        "python3" or "python" => """
            # Đọc dữ liệu theo đề bài.
            # Viết phần xử lý và in kết quả tại đây.

            """,
        "cpp" or "cpp14" or "cpp17" or "cpp20" => """
            #include <iostream>
            using namespace std;

            int main()
            {
                // Đọc dữ liệu theo đề bài.
                // Viết phần xử lý và in kết quả tại đây.

                return 0;
            }
            """,
        "java" => """
            import java.util.Scanner;

            public class Main {
                public static void main(String[] args) {
                    Scanner sc = new Scanner(System.in);
                    // Đọc dữ liệu theo đề bài.
                    // Viết phần xử lý và in kết quả tại đây.

                }
            }
            """,
        _ => ""
    };
}
