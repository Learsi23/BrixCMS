using BrixCMS.Open.Areas.Manager.Models;
using BrixCMS.Open.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BrixCMS.Open.Areas.Manager.Controllers
{
    // Every action requires "media" (previously only Index checked it). Paths coming from the
    // request always go through SafePath, so nothing can reach outside wwwroot/uploads.
    [Area("Manager")]
    [Authorize(Policy = "Permission:media")]
    [AutoValidateAntiforgeryToken]
    public class MediaController : Controller
    {
        private readonly IWebHostEnvironment _env;
        private readonly string _basePath;

        public MediaController(IWebHostEnvironment env)
        {
            _env = env;
            _basePath = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));
            if (!Directory.Exists(_basePath)) Directory.CreateDirectory(_basePath);
        }

        public IActionResult Index(string folder = "", bool picker = false)
        {
            ViewBag.PickerMode = picker;

            var currentPath = SafePath.Resolve(_basePath, folder);
            if (currentPath == null || !Directory.Exists(currentPath))
            {
                currentPath = _basePath;
                folder = "";
            }

            ViewBag.CurrentFolder = folder;

            // Construir breadcrumbs
            var breadcrumbs = new List<(string Name, string Path)>();
            if (!string.IsNullOrEmpty(folder))
            {
                var parts = folder.Split('/');
                var accumulatedPath = "";
                foreach (var part in parts)
                {
                    accumulatedPath = string.IsNullOrEmpty(accumulatedPath) ? part : accumulatedPath + "/" + part;
                    breadcrumbs.Add((part, accumulatedPath));
                }
            }
            ViewBag.Breadcrumbs = breadcrumbs;

            var model = new MediaViewModel
            {
                Folders = Directory.GetDirectories(currentPath)
                    .Select(Path.GetFileName)
                    .OrderBy(f => f)
                    .ToList()!,
                Files = Directory.GetFiles(currentPath)
                    .Where(f => IsImageFile(f))
                    .Select(Path.GetFileName)
                    .OrderBy(f => f)
                    .ToList()!,
                AllFolders = new List<string> { "" }.Concat(GetAllFoldersRecursive("")).ToList()
            };

            return View(model);
        }

        private static readonly HashSet<string> _allowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/png", "image/gif", "image/webp", "image/svg+xml",
            "video/mp4", "video/webm",
            "application/pdf"
        };

        // Content-Type is whatever the client claims, so the extension is checked as well — an
        // "image/png" upload named x.html would otherwise be served as a same-origin HTML page.
        private static readonly HashSet<string> _allowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg",
            ".mp4", ".webm",
            ".pdf"
        };

        [HttpPost]
        public async Task<IActionResult> Upload(string folder, IFormFile file)
        {
            const long MaxImageBytes = 10 * 1024 * 1024; // 10 MB
            if (file != null && file.Length > MaxImageBytes)
            {
                TempData["Error"] = $"File too large ({file.Length / 1024 / 1024} MB). Maximum allowed: 10 MB.";
                return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
            }
            if (file != null && (!_allowedMimeTypes.Contains(file.ContentType) ||
                                 !_allowedExtensions.Contains(Path.GetExtension(file.FileName))))
            {
                TempData["Error"] = $"File type '{file.ContentType}' is not allowed.";
                return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
            }
            if (file != null && file.Length > 0)
            {
                var uploadPath = SafePath.Resolve(_basePath, folder);
                var filePath = uploadPath == null ? null : SafePath.ResolveEntry(uploadPath, Path.GetFileName(file.FileName));
                if (uploadPath == null || filePath == null)
                {
                    TempData["Error"] = "Invalid file name or folder.";
                    return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
                }

                Directory.CreateDirectory(uploadPath);

                // Avoid overwriting existing files
                if (System.IO.File.Exists(filePath))
                {
                    var fileNameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
                    var extension = Path.GetExtension(filePath);
                    var counter = 1;

                    while (System.IO.File.Exists(filePath))
                    {
                        filePath = Path.Combine(uploadPath, $"{fileNameWithoutExt}_{counter}{extension}");
                        counter++;
                    }
                }

                using var stream = new FileStream(filePath, FileMode.Create);
                await file.CopyToAsync(stream);
            }

            return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
        }

        [HttpPost]
        public IActionResult CreateFolder(string folder, string newFolderName)
        {
            if (!string.IsNullOrEmpty(newFolderName))
            {
                // Validar nombre de carpeta (sin caracteres especiales)
                newFolderName = SanitizeFolderName(newFolderName);

                var currentPath = SafePath.Resolve(_basePath, folder);
                var newFolderPath = currentPath == null || newFolderName.Length == 0
                    ? null
                    : SafePath.ResolveEntry(currentPath, newFolderName);

                if (newFolderPath == null)
                    TempData["Error"] = "Invalid folder name.";
                else
                    Directory.CreateDirectory(newFolderPath);
            }

            return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
        }

        [HttpPost]
        public IActionResult Delete(string folder, string fileName)
        {
            var filePath = SafePath.ResolveEntry(_basePath, folder, fileName);

            if (filePath != null && System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
        }

        [HttpPost]
        public IActionResult MoveFile(string sourceFolder, string fileName, string targetFolder, bool picker = false)
        {
            var src = SafePath.ResolveEntry(_basePath, sourceFolder, fileName);
            var dstDir = SafePath.Resolve(_basePath, targetFolder);

            if (src == null || dstDir == null)
                return RedirectToAction("Index", new { folder = sourceFolder, picker });

            if (System.IO.File.Exists(src))
            {
                if (!Directory.Exists(dstDir)) Directory.CreateDirectory(dstDir);

                var name = Path.GetFileName(src);
                var dst = Path.Combine(dstDir, name);
                if (System.IO.File.Exists(dst))
                {
                    var nameNoExt = Path.GetFileNameWithoutExtension(name);
                    var ext = Path.GetExtension(name);
                    var counter = 1;
                    while (System.IO.File.Exists(dst))
                        dst = Path.Combine(dstDir, $"{nameNoExt}_{counter++}{ext}");
                }
                System.IO.File.Move(src, dst);
            }

            return RedirectToAction("Index", new { folder = sourceFolder, picker });
        }

        [HttpPost]
        public IActionResult MoveFolder(string parentFolder, string folderName, string targetParent, bool picker = false)
        {
            var src = SafePath.ResolveEntry(_basePath, parentFolder, folderName);
            var dstParentDir = SafePath.Resolve(_basePath, targetParent);

            if (src == null || dstParentDir == null)
                return RedirectToAction("Index", new { folder = parentFolder, picker });

            var dst = Path.Combine(dstParentDir, Path.GetFileName(src));

            if (dst.StartsWith(src + Path.DirectorySeparatorChar) || dst == src)
            {
                TempData["Error"] = "Cannot move a folder into itself.";
                return RedirectToAction("Index", new { folder = parentFolder, picker });
            }

            if (Directory.Exists(src))
            {
                if (Directory.Exists(dst))
                {
                    TempData["Error"] = $"A folder named '{Path.GetFileName(src)}' already exists in the destination.";
                }
                else
                {
                    if (!Directory.Exists(dstParentDir)) Directory.CreateDirectory(dstParentDir);
                    Directory.Move(src, dst);
                }
            }

            return RedirectToAction("Index", new { folder = parentFolder, picker });
        }

        [HttpPost]
        public IActionResult DeleteFolder(string folder, string folderName, bool force = false)
        {
            // ResolveEntry: "" or "." must never resolve to uploads/ itself.
            var folderPath = SafePath.ResolveEntry(_basePath, folder, folderName);

            if (folderPath != null && Directory.Exists(folderPath))
            {
                bool isEmpty = !Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories).Any();
                if (isEmpty || force)
                    Directory.Delete(folderPath, recursive: true);
                else
                    TempData["Error"] = "Folder is not empty. Use force delete to remove it with all its contents.";
            }

            return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
        }

        // -- POST /Manager/Media/DeleteMultiple -------------------------------
        /// <summary>Batch-deletes a list of files and/or folders in the current folder.</summary>
        [HttpPost]
        public IActionResult DeleteMultiple(
            string folder,
            [FromForm] List<string> files,
            [FromForm] List<string> folders,
            bool force = false)
        {
            var currentPath = SafePath.Resolve(_basePath, folder);
            if (currentPath == null)
                return RedirectToAction("Index", new { picker = Request.Query["picker"] });

            foreach (var fileName in files ?? new List<string>())
            {
                var filePath = SafePath.ResolveEntry(currentPath, fileName);
                if (filePath != null && System.IO.File.Exists(filePath))
                    System.IO.File.Delete(filePath);
            }

            foreach (var folderName in folders ?? new List<string>())
            {
                var folderPath = SafePath.ResolveEntry(currentPath, folderName);
                if (folderPath != null && Directory.Exists(folderPath))
                {
                    bool isEmpty = !Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories).Any();
                    if (isEmpty || force)
                        Directory.Delete(folderPath, recursive: true);
                }
            }

            return RedirectToAction("Index", new { folder, picker = Request.Query["picker"] });
        }

        private List<string> GetAllFoldersRecursive(string relPath)
        {
            var result = new List<string>();
            var absPath = string.IsNullOrEmpty(relPath) ? _basePath : Path.Combine(_basePath, relPath);
            if (!Directory.Exists(absPath)) return result;
            foreach (var dir in Directory.GetDirectories(absPath).OrderBy(d => d))
            {
                var name = Path.GetFileName(dir);
                var sub = string.IsNullOrEmpty(relPath) ? name : relPath + "/" + name;
                result.Add(sub);
                result.AddRange(GetAllFoldersRecursive(sub));
            }
            return result;
        }

        // -- GET /Manager/Media/ListFolder?folder=figma/BrixCMS/spring-1 ----------
        /// <summary>Returns a simple list of image file names inside the given uploads sub-folder.
        /// Used by the Figma "Cached Pages" panel to show preview thumbnails.</summary>
        [HttpGet]
        public IActionResult ListFolder([FromQuery] string folder = "")
        {
            var absPath = SafePath.Resolve(_basePath, folder);

            if (absPath == null || !Directory.Exists(absPath))
                return Json(new { files = new List<string>() });

            var files = Directory.GetFiles(absPath)
                .Where(f => IsImageFile(f))
                .Select(Path.GetFileName)
                .OrderBy(f => f)
                .ToList();

            return Json(new { files });
        }

        private bool IsImageFile(string fileName)
        {
            var extensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".svg" };
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return extensions.Contains(ext);
        }

        private string SanitizeFolderName(string name)
        {
            // Eliminar caracteres no v�lidos
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c.ToString(), "");
            }

            // Reemplazar espacios por guiones
            name = name.Replace(" ", "-").Trim();

            return name;
        }
    }
}
