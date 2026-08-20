using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace eShopLegacyMVC.Models.Infrastructure
{
    public static class CatalogDBSeeder
    {
        private const string CatalogItemHiLoSequenceScript = @"Models/Infrastructure/dbo.catalog_hilo.Sequence.sql";
        private const string CatalogBrandHiLoSequenceScript = @"Models/Infrastructure/dbo.catalog_brand_hilo.Sequence.sql";
        private const string CatalogTypeHiLoSequenceScript = @"Models/Infrastructure/dbo.catalog_type_hilo.Sequence.sql";
        private const string DBCatalogSequenceName = "catalog_type_hilo";
        private const string DBBrandSequenceName = "catalog_brand_hilo";

        public static void Seed(CatalogDBContext context, CatalogItemHiLoGenerator indexGenerator, IConfiguration config, IWebHostEnvironment env)
        {
            context.Database.EnsureCreated();

            if (context.CatalogItems.Any())
            {
                return; // already seeded
            }

            bool useCustomizationData = config.GetValue<bool>("UseCustomizationData");
            string contentRootPath = env.ContentRootPath;

            ExecuteScript(context, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CatalogItemHiLoSequenceScript));
            ExecuteScript(context, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CatalogBrandHiLoSequenceScript));
            ExecuteScript(context, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CatalogTypeHiLoSequenceScript));

            AddCatalogTypes(context, useCustomizationData, contentRootPath);
            AddCatalogBrands(context, useCustomizationData, contentRootPath);
            AddCatalogItems(context, indexGenerator, useCustomizationData, contentRootPath);

            if (useCustomizationData)
            {
                AddCatalogItemPictures(contentRootPath);
            }
        }

        private static void AddCatalogTypes(CatalogDBContext context, bool useCustomizationData, string contentRootPath)
        {
            var preconfiguredTypes = useCustomizationData
                ? GetCatalogTypesFromFile(contentRootPath)
                : PreconfiguredData.GetPreconfiguredCatalogTypes();

            int sequenceId = GetSequenceIdFromSelectedDBSequence(context, DBCatalogSequenceName);
            foreach (var type in preconfiguredTypes)
            {
                type.Id = sequenceId;
                context.CatalogTypes.Add(type);
                sequenceId++;
            }
            context.SaveChanges();
        }

        private static void AddCatalogBrands(CatalogDBContext context, bool useCustomizationData, string contentRootPath)
        {
            var preconfiguredBrands = useCustomizationData
                ? GetCatalogBrandsFromFile(contentRootPath)
                : PreconfiguredData.GetPreconfiguredCatalogBrands();

            int sequenceId = GetSequenceIdFromSelectedDBSequence(context, DBBrandSequenceName);
            foreach (var brand in preconfiguredBrands)
            {
                brand.Id = sequenceId;
                context.CatalogBrands.Add(brand);
                sequenceId++;
            }
            context.SaveChanges();
        }

        private static void AddCatalogItems(CatalogDBContext context, CatalogItemHiLoGenerator indexGenerator, bool useCustomizationData, string contentRootPath)
        {
            var preconfiguredItems = useCustomizationData
                ? GetCatalogItemsFromFile(context, contentRootPath)
                : PreconfiguredData.GetPreconfiguredCatalogItems();

            foreach (var item in preconfiguredItems)
            {
                item.Id = indexGenerator.GetNextSequenceValue(context);
                context.CatalogItems.Add(item);
            }
            context.SaveChanges();
        }

        private static IEnumerable<CatalogType> GetCatalogTypesFromFile(string contentRootPath)
        {
            string csvFileCatalogTypes = Path.Combine(contentRootPath, "Setup", "CatalogTypes.csv");
            if (!File.Exists(csvFileCatalogTypes))
                return PreconfiguredData.GetPreconfiguredCatalogTypes();

            string[] requiredHeaders = { "catalogtype" };
            var csvheaders = GetHeaders(csvFileCatalogTypes, requiredHeaders);

            return File.ReadAllLines(csvFileCatalogTypes)
                .Skip(1)
                .Select(CreateCatalogType)
                .Where(x => x != null);
        }

        private static CatalogType CreateCatalogType(string type)
        {
            type = type.Trim('"').Trim();
            if (string.IsNullOrEmpty(type))
                throw new Exception("catalog Type Name is empty");
            return new CatalogType { Type = type };
        }

        private static IEnumerable<CatalogBrand> GetCatalogBrandsFromFile(string contentRootPath)
        {
            string csvFileCatalogBrands = Path.Combine(contentRootPath, "Setup", "CatalogBrands.csv");
            if (!File.Exists(csvFileCatalogBrands))
                return PreconfiguredData.GetPreconfiguredCatalogBrands();

            string[] requiredHeaders = { "catalogbrand" };
            GetHeaders(csvFileCatalogBrands, requiredHeaders);

            return File.ReadAllLines(csvFileCatalogBrands)
                .Skip(1)
                .Select(CreateCatalogBrand)
                .Where(x => x != null);
        }

        private static CatalogBrand CreateCatalogBrand(string brand)
        {
            brand = brand.Trim('"').Trim();
            if (string.IsNullOrEmpty(brand))
                throw new Exception("catalog Brand Name is empty");
            return new CatalogBrand { Brand = brand };
        }

        private static IEnumerable<CatalogItem> GetCatalogItemsFromFile(CatalogDBContext context, string contentRootPath)
        {
            string csvFileCatalogItems = Path.Combine(contentRootPath, "Setup", "CatalogItems.csv");
            if (!File.Exists(csvFileCatalogItems))
                return PreconfiguredData.GetPreconfiguredCatalogItems();

            string[] requiredHeaders = { "catalogtypename", "catalogbrandname", "description", "name", "price", "picturefilename" };
            string[] optionalHeaders = { "availablestock", "restockthreshold", "maxstockthreshold", "onreorder" };
            var csvheaders = GetHeaders(csvFileCatalogItems, requiredHeaders, optionalHeaders);

            var catalogTypeIdLookup = context.CatalogTypes.ToDictionary(ct => ct.Type, ct => ct.Id);
            var catalogBrandIdLookup = context.CatalogBrands.ToDictionary(ct => ct.Brand, ct => ct.Id);

            return File.ReadAllLines(csvFileCatalogItems)
                .Skip(1)
                .Select(row => Regex.Split(row, ",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)"))
                .Select(column => CreateCatalogItem(column, csvheaders, catalogTypeIdLookup, catalogBrandIdLookup))
                .Where(x => x != null);
        }

        private static CatalogItem CreateCatalogItem(string[] column, string[] headers, Dictionary<string, int> catalogTypeIdLookup, Dictionary<string, int> catalogBrandIdLookup)
        {
            if (column.Length != headers.Length)
                throw new Exception($"column count '{column.Length}' not the same as headers count '{headers.Length}'");

            string catalogTypeName = column[Array.IndexOf(headers, "catalogtypename")].Trim('"').Trim();
            if (!catalogTypeIdLookup.ContainsKey(catalogTypeName))
                throw new Exception($"type={catalogTypeName} does not exist in catalogTypes");

            string catalogBrandName = column[Array.IndexOf(headers, "catalogbrandname")].Trim('"').Trim();
            if (!catalogBrandIdLookup.ContainsKey(catalogBrandName))
                throw new Exception($"brand={catalogBrandName} does not exist in catalogBrands");

            string priceString = column[Array.IndexOf(headers, "price")].Trim('"').Trim();
            if (!decimal.TryParse(priceString, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal price))
                throw new Exception($"price={priceString} is not a valid decimal number");

            var catalogItem = new CatalogItem
            {
                CatalogTypeId = catalogTypeIdLookup[catalogTypeName],
                CatalogBrandId = catalogBrandIdLookup[catalogBrandName],
                Description = column[Array.IndexOf(headers, "description")].Trim('"').Trim(),
                Name = column[Array.IndexOf(headers, "name")].Trim('"').Trim(),
                Price = price,
                PictureFileName = column[Array.IndexOf(headers, "picturefilename")].Trim('"').Trim(),
            };

            int availableStockIndex = Array.IndexOf(headers, "availablestock");
            if (availableStockIndex != -1)
            {
                string val = column[availableStockIndex].Trim('"').Trim();
                if (!string.IsNullOrEmpty(val) && int.TryParse(val, out int availableStock))
                    catalogItem.AvailableStock = availableStock;
            }

            int restockThresholdIndex = Array.IndexOf(headers, "restockthreshold");
            if (restockThresholdIndex != -1)
            {
                string val = column[restockThresholdIndex].Trim('"').Trim();
                if (!string.IsNullOrEmpty(val) && int.TryParse(val, out int restockThreshold))
                    catalogItem.RestockThreshold = restockThreshold;
            }

            int maxStockThresholdIndex = Array.IndexOf(headers, "maxstockthreshold");
            if (maxStockThresholdIndex != -1)
            {
                string val = column[maxStockThresholdIndex].Trim('"').Trim();
                if (!string.IsNullOrEmpty(val) && int.TryParse(val, out int maxStockThreshold))
                    catalogItem.MaxStockThreshold = maxStockThreshold;
            }

            int onReorderIndex = Array.IndexOf(headers, "onreorder");
            if (onReorderIndex != -1)
            {
                string val = column[onReorderIndex].Trim('"').Trim();
                if (!string.IsNullOrEmpty(val) && bool.TryParse(val, out bool onReorder))
                    catalogItem.OnReorder = onReorder;
            }

            return catalogItem;
        }

        private static string[] GetHeaders(string csvfile, string[] requiredHeaders, string[] optionalHeaders = null)
        {
            string[] csvheaders = File.ReadLines(csvfile).First().ToLowerInvariant().Split(',');

            if (csvheaders.Length < requiredHeaders.Length)
                throw new Exception($"requiredHeader count '{requiredHeaders.Length}' is bigger than csv header count '{csvheaders.Length}'");

            if (optionalHeaders != null && csvheaders.Length > requiredHeaders.Length + optionalHeaders.Length)
                throw new Exception($"csv header count '{csvheaders.Length}' is larger than required '{requiredHeaders.Length}' and optional '{optionalHeaders.Length}' headers count");

            foreach (var requiredHeader in requiredHeaders)
            {
                if (!csvheaders.Contains(requiredHeader.ToLowerInvariant()))
                    throw new Exception($"does not contain required header '{requiredHeader}'");
            }

            return csvheaders;
        }

        private static int GetSequenceIdFromSelectedDBSequence(CatalogDBContext context, string dbSequenceName)
        {
            var connection = context.Database.GetDbConnection();
            var wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen) connection.Open();

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT NEXT VALUE FOR {dbSequenceName}";
                return (int)(long)command.ExecuteScalar();
            }
            finally
            {
                if (!wasOpen) connection.Close();
            }
        }

        private static void ExecuteScript(CatalogDBContext context, string scriptFilePath)
        {
            if (!File.Exists(scriptFilePath))
                return;
            var script = File.ReadAllText(scriptFilePath);
            context.Database.ExecuteSqlRaw(script);
        }

        private static void AddCatalogItemPictures(string contentRootPath)
        {
            var picturePath = new DirectoryInfo(Path.Combine(contentRootPath, "Pics"));
            if (!picturePath.Exists) picturePath.Create();

            foreach (var file in picturePath.GetFiles())
                file.Delete();

            string zipFileCatalogItemPictures = Path.Combine(contentRootPath, "Setup", "CatalogItems.zip");
            if (File.Exists(zipFileCatalogItemPictures))
            {
                ZipFile.ExtractToDirectory(zipFileCatalogItemPictures, picturePath.ToString());
            }
        }
    }
}
