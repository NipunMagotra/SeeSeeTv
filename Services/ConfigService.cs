using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CPPlusViewer.Models;

namespace CPPlusViewer.Services
{
    public class ConfigService
    {
        private readonly string _filePath;

        public ConfigService()
        {
            string appDataPath = Environment.GetFolderPath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).Length > 0 
                ? Environment.SpecialFolder.ApplicationData 
                : Environment.SpecialFolder.LocalApplicationData);
            
            string appDir = Path.Combine(appDataPath, "SeeSeeTv");
            string oldAppDir = Path.Combine(appDataPath, "CPPlusViewer");
            
            if (!Directory.Exists(appDir))
            {
                Directory.CreateDirectory(appDir);

                // Migrate configuration if it exists in the old folder
                string oldFilePath = Path.Combine(oldAppDir, "cameras.json");
                string newFilePath = Path.Combine(appDir, "cameras.json");
                if (File.Exists(oldFilePath))
                {
                    try
                    {
                        File.Copy(oldFilePath, newFilePath, true);
                    }
                    catch
                    {
                        // Ignore migration copy errors
                    }
                }
            }

            _filePath = Path.Combine(appDir, "cameras.json");
        }

        public List<CameraConfig> LoadConfigs()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    var list = JsonSerializer.Deserialize<List<CameraConfig>>(json);
                    return list ?? new List<CameraConfig>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load configurations: {ex.Message}");
            }

            return new List<CameraConfig>();
        }

        public void SaveConfigs(List<CameraConfig> configs)
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(configs, options);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to save configurations: {ex.Message}");
            }
        }
    }
}
