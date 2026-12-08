using System;
using System.IO;
using System.Xml.Serialization;

namespace AuroraDock
{
    /// <summary>Persiste preferências em XML, preservando backup e arquivos que falharam na leitura.</summary>
    public class ConfigStore
    {
        public readonly string DirectoryPath;
        public string FilePath { get { return Path.Combine(DirectoryPath, "settings.xml"); } }
        public string Warning { get; private set; }
        public ConfigStore(string directory) { DirectoryPath = directory; }
        /// <summary>Carrega e normaliza o XML; em falha recuperável, preserva o original e retorna os padrões.</summary>
        public DockConfig Load()
        {
            if (!File.Exists(FilePath)) return DockConfig.Defaults();
            try
            {
                using (var stream = File.OpenRead(FilePath))
                {
                    var config = (DockConfig)new XmlSerializer(typeof(DockConfig)).Deserialize(stream);
                    config.Normalize(); return config;
                }
            }
            catch (Exception e)
            {
                if (!(e is InvalidOperationException) && !(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                Warning = "As configurações não puderam ser lidas. Os padrões foram carregados; o arquivo original foi preservado.";
                try { File.Copy(FilePath, FilePath + ".recovery-" + DateTime.Now.ToString("yyyyMMddHHmmssfff")); }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
                return DockConfig.Defaults();
            }
        }
        /// <summary>Grava em arquivo temporário e substitui o destino com backup da versão anterior.</summary>
        public void Save(DockConfig config)
        {
            config.Normalize(); Directory.CreateDirectory(DirectoryPath);
            string temp = FilePath + ".tmp";
            using (var stream = File.Create(temp)) new XmlSerializer(typeof(DockConfig)).Serialize(stream, config);
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, FilePath + ".bak");
            else File.Move(temp, FilePath);
        }
    }
}
