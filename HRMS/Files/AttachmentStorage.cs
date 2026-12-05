namespace HRMS.Files
{
    using Microsoft.AspNetCore.Components.Forms;

    namespace HRMS.Files
    {
        public interface IAttachmentStorage
        {
            Task<(string? Path, string? Error)> SaveAsync(IBrowserFile file);

            void Delete(string? relativePath);

            string? GetFullPath(string? fileName);
        }

        public class AttachmentStorage(IWebHostEnvironment environment) : IAttachmentStorage
        {
            public const long MaxFileSize = 2 * 1024 * 1024;

            private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

            // Outside wwwroot, so files cannot be opened by guessing a URL
            private string UploadFolder => Path.Combine(environment.ContentRootPath, "App_Data", "uploads");

            public async Task<(string? Path, string? Error)> SaveAsync(IBrowserFile file)
            {
                var extension = Path.GetExtension(file.Name).ToLowerInvariant();

                if (!AllowedExtensions.Contains(extension))
                {
                    return (null, "Only PDF, JPG and PNG files are allowed.");
                }

                if (file.Size > MaxFileSize)
                {
                    return (null, "The file cannot be larger than 2 MB.");
                }

                Directory.CreateDirectory(UploadFolder);

                // Random name: never trust the name sent by the browser
                var fileName = $"{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(UploadFolder, fileName);

                await using var source = file.OpenReadStream(MaxFileSize);
                await using var target = File.Create(fullPath);
                await source.CopyToAsync(target);

                return (fileName, null);
            }

            public void Delete(string? relativePath)
            {
                if (string.IsNullOrWhiteSpace(relativePath))
                {
                    return;
                }

                // GetFileName strips any folder part, so a crafted path cannot leave the upload folder
                var fullPath = Path.Combine(UploadFolder, Path.GetFileName(relativePath));

                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }

            public string? GetFullPath(string? fileName)
            {
                if (string.IsNullOrWhiteSpace(fileName))
                {
                    return null;
                }

                // GetFileName strips any folder part, so the path cannot leave the upload folder
                var fullPath = Path.Combine(UploadFolder, Path.GetFileName(fileName));

                return File.Exists(fullPath) ? fullPath : null;
            }
        }
    }
}
