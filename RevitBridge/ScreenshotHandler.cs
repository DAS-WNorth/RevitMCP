using System;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitBridge
{
    public class ScreenshotResult
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("file_path")]
        public string FilePath { get; set; }

        [JsonPropertyName("image_data")]
        public string ImageData { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }

        [JsonPropertyName("format")]
        public string Format { get; set; }

        [JsonPropertyName("visual_style_applied")]
        public bool? VisualStyleApplied { get; set; }

        [JsonPropertyName("error_code")]
        public int ErrorCode { get; set; }

        [JsonPropertyName("error_message")]
        public string ErrorMessage { get; set; }
    }

    public class ViewControlParams
    {
        public XYZ EyePosition { get; set; }
        public XYZ TargetPosition { get; set; }
        public XYZ UpDirection { get; set; }
    }

    public class ScreenshotHandler
    {
        private readonly UIApplication _uiapp;

        public ScreenshotHandler(UIApplication uiapp)
        {
            _uiapp = uiapp;
        }

        public ScreenshotResult TakeScreenshot(
            string viewName,
            int? width,
            int? height,
            string format,
            string visualStyle,
            ViewControlParams viewControl,
            string outputPath)
        {
            var result = new ScreenshotResult
            {
                Format = format ?? "png"
            };

            try
            {
                Document doc = _uiapp.ActiveUIDocument?.Document;
                if (doc == null)
                {
                    result.Success = false;
                    result.ErrorCode = -32004;
                    result.ErrorMessage = "No active document: A Revit document must be open to take screenshots";
                    return result;
                }

                // Validate format
                if (!IsValidFormat(result.Format))
                {
                    result.Success = false;
                    result.ErrorCode = -32006;
                    result.ErrorMessage = $"Invalid image format: '{result.Format}' is not supported. Use 'png', 'jpg', or 'bmp'";
                    return result;
                }

                View view;
                View3D tempView = null;
                bool createdTempView = false;

                try
                {
                    // Determine which view to use
                    if (viewControl != null)
                    {
                        // Create temporary 3D view with custom camera
                        tempView = CreateTemporary3DView(doc, viewControl, visualStyle);
                        view = tempView;
                        createdTempView = true;
                        result.VisualStyleApplied = true;
                    }
                    else if (!string.IsNullOrEmpty(viewName))
                    {
                        // Find named view
                        view = FindViewByName(doc, viewName);
                        if (view == null)
                        {
                            result.Success = false;
                            result.ErrorCode = -32005;
                            result.ErrorMessage = $"View not found: View '{viewName}' does not exist in the document";
                            return result;
                        }

                        // Try to apply visual style
                        if (!string.IsNullOrEmpty(visualStyle))
                        {
                            result.VisualStyleApplied = TryApplyVisualStyle(view, visualStyle);
                        }
                    }
                    else
                    {
                        // Use active view
                        view = _uiapp.ActiveUIDocument.ActiveView;
                        if (view == null)
                        {
                            result.Success = false;
                            result.ErrorCode = -32004;
                            result.ErrorMessage = "No active view";
                            return result;
                        }

                        // Try to apply visual style
                        if (!string.IsNullOrEmpty(visualStyle))
                        {
                            result.VisualStyleApplied = TryApplyVisualStyle(view, visualStyle);
                        }
                    }

                    // Generate file path (without extension - Revit adds it)
                    string filePathWithoutExtension;
                    if (string.IsNullOrEmpty(outputPath))
                    {
                        // For base64 return, use temp file
                        filePathWithoutExtension = Path.Combine(Path.GetTempPath(), $"revit_screenshot_{Guid.NewGuid()}");
                    }
                    else
                    {
                        // Use the provided output path without extension
                        filePathWithoutExtension = Path.Combine(
                            Path.GetDirectoryName(outputPath),
                            Path.GetFileNameWithoutExtension(outputPath)
                        );
                    }

                    // Set up image export options
                    ImageExportOptions exportOptions = new ImageExportOptions
                    {
                        ZoomType = ZoomFitType.FitToPage,
                        PixelSize = width ?? 1920,
                        FilePath = filePathWithoutExtension,
                        FitDirection = FitDirectionType.Horizontal,
                        HLRandWFViewsFileType = GetImageFileType(result.Format),
                        ShadowViewsFileType = GetImageFileType(result.Format),
                        ImageResolution = ImageResolution.DPI_72,
                        ExportRange = ExportRange.SetOfViews
                    };

                    exportOptions.SetViewsAndSheets(new[] { view.Id });

                    // Export the image
                    using (Transaction trans = new Transaction(doc, "Export Screenshot"))
                    {
                        trans.Start();
                        doc.ExportImage(exportOptions);
                        trans.RollBack(); // We don't need to save changes
                    }

                    // Find the exported file (Revit adds extension and potentially numbering)
                    string directory = Path.GetDirectoryName(filePathWithoutExtension);
                    string baseName = Path.GetFileName(filePathWithoutExtension);
                    string exportedFile = FindExportedFile(directory, baseName, result.Format);

                    if (exportedFile == null)
                    {
                        result.Success = false;
                        result.ErrorCode = -32603;
                        result.ErrorMessage = "Screenshot was exported but file could not be found";
                        return result;
                    }

                    // Get actual dimensions
                    using (var img = System.Drawing.Image.FromFile(exportedFile))
                    {
                        result.Width = img.Width;
                        result.Height = img.Height;
                    }

                    if (string.IsNullOrEmpty(outputPath))
                    {
                        // Return base64
                        byte[] imageBytes = File.ReadAllBytes(exportedFile);
                        result.ImageData = Convert.ToBase64String(imageBytes);

                        // Clean up temp file
                        try { File.Delete(exportedFile); } catch { }
                    }
                    else
                    {
                        // Move to specified output path
                        try
                        {
                            if (File.Exists(outputPath))
                            {
                                File.Delete(outputPath);
                            }
                            File.Move(exportedFile, outputPath);
                            result.FilePath = outputPath;
                        }
                        catch (Exception ex)
                        {
                            result.Success = false;
                            result.ErrorCode = -32007;
                            result.ErrorMessage = $"File write error: {ex.Message}";
                            return result;
                        }
                    }

                    result.Success = true;
                    return result;
                }
                finally
                {
                    // Clean up temporary view
                    if (createdTempView && tempView != null)
                    {
                        using (Transaction trans = new Transaction(doc, "Delete Temp View"))
                        {
                            trans.Start();
                            doc.Delete(tempView.Id);
                            trans.Commit();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorCode = -32603;
                result.ErrorMessage = $"Internal error: {ex.Message} | Type: {ex.GetType().Name}";

                // Log to console for debugging
                System.Diagnostics.Debug.WriteLine($"Screenshot error: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Stack trace: {ex.StackTrace}");

                return result;
            }
        }

        private View3D CreateTemporary3DView(Document doc, ViewControlParams viewControl, string visualStyle)
        {
            // Create a new 3D view
            ViewFamilyType viewFamilyType = new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(vft => vft.ViewFamily == ViewFamily.ThreeDimensional);

            if (viewFamilyType == null)
            {
                throw new InvalidOperationException("No 3D view family type found");
            }

            View3D view3D;
            using (Transaction trans = new Transaction(doc, "Create Temp View"))
            {
                trans.Start();
                // Create perspective view for better interior visualization
                view3D = View3D.CreatePerspective(doc, viewFamilyType.Id);
                view3D.Name = $"_TempScreenshot_{Guid.NewGuid()}";
                trans.Commit();
            }

            // Set camera orientation - calculate orthonormal coordinate system
            XYZ generalUp = viewControl.UpDirection ?? new XYZ(0, 0, 1);
            XYZ forward = (viewControl.TargetPosition - viewControl.EyePosition).Normalize();

            // Calculate right direction (perpendicular to both forward and general up)
            XYZ right = forward.CrossProduct(generalUp);

            // If forward and generalUp are parallel, use a different up vector
            if (right.GetLength() < 0.001)
            {
                // Forward is parallel to generalUp, choose alternate up direction
                generalUp = Math.Abs(forward.Z) < 0.9 ? new XYZ(0, 0, 1) : new XYZ(1, 0, 0);
                right = forward.CrossProduct(generalUp);
            }
            right = right.Normalize();

            // Calculate true perpendicular up direction
            XYZ upDirection = right.CrossProduct(forward).Normalize();

            ViewOrientation3D orientation = new ViewOrientation3D(
                viewControl.EyePosition,
                upDirection,
                forward
            );

            using (Transaction trans = new Transaction(doc, "Set View Orientation"))
            {
                trans.Start();
                view3D.SetOrientation(orientation);
                view3D.SaveOrientationAndLock();

                // Apply visual style
                if (!string.IsNullOrEmpty(visualStyle))
                {
                    TryApplyVisualStyle(view3D, visualStyle);
                }

                trans.Commit();
            }

            return view3D;
        }

        private bool TryApplyVisualStyle(View view, string visualStyleName)
        {
            try
            {
                DisplayStyle displayStyle = ParseVisualStyle(visualStyleName);
                if (displayStyle != DisplayStyle.Realistic) // Realistic is default, no need to set
                {
                    view.DisplayStyle = displayStyle;
                }
                return true;
            }
            catch
            {
                // View template or other constraint prevented style change
                return false;
            }
        }

        private DisplayStyle ParseVisualStyle(string styleName)
        {
            return styleName?.ToLower() switch
            {
                "wireframe" => DisplayStyle.Wireframe,
                "hidden_line" => DisplayStyle.HLR,
                "shaded" => DisplayStyle.Shading,
                "consistent_colors" => DisplayStyle.ShadingWithEdges,
                "realistic" => DisplayStyle.Realistic,
                "ray_trace" => DisplayStyle.Realistic, // Ray trace requires separate rendering
                _ => DisplayStyle.Realistic
            };
        }

        private View FindViewByName(Document doc, string viewName)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .FirstOrDefault(v => v.Name.Equals(viewName, StringComparison.OrdinalIgnoreCase));
        }

        private bool IsValidFormat(string format)
        {
            return format == "png" || format == "jpg" || format == "bmp";
        }

        private ImageFileType GetImageFileType(string format)
        {
            return format switch
            {
                "png" => ImageFileType.PNG,
                "jpg" => ImageFileType.JPEGLossless,
                "bmp" => ImageFileType.BMP,
                _ => ImageFileType.PNG
            };
        }

        private string FindExportedFile(string directory, string baseName, string format)
        {
            // Revit may add numbering or other suffixes
            string[] possibleExtensions = new[] { $".{format}", ".png", ".jpg", ".bmp" };

            foreach (var ext in possibleExtensions)
            {
                // Try exact match first
                string exactPath = Path.Combine(directory, baseName + ext);
                if (File.Exists(exactPath))
                    return exactPath;

                // Try with numbering (0001, etc.)
                var files = Directory.GetFiles(directory, baseName + "*" + ext);
                if (files.Length > 0)
                    return files[0];
            }

            return null;
        }
    }
}
