using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Data.SQLite;
using System.IO;

namespace GT4SaveEditor.Database
{
    public class GT4Database : IDisposable
    {
        private readonly SQLiteConnection _sConn;
        public string FileName { get; }

        private Dictionary<int, CachedCar> _cachedCarsByCode = [];
        private Dictionary<string, CachedCar> _cachedCarsByLabel = [];
        private Dictionary<(int, int), uint> _cachedVariationColors = [];

        private Dictionary<string, CachedRace> _cachedRacesByLabel = [];

        private Dictionary<int, string> _cachedCourseLabels = [];

        public class CachedCar
        {
            public string Label { get; set; }
            public string Name { get; set; }
            public int VariationID { get; set; }
        }

        public class CachedRace
        {
            public int RowId { get; set; }
            public int CourseId { get; set; }
        }


        public GT4Database(string fileName)
        {
            FileName = fileName;
            _sConn = new SQLiteConnection($"Data Source={fileName};Version=3;Read Only=True;FailIfMissing=True;");
            try
            {
                _sConn.Open();
                CacheDbCarInfo();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose() => _sConn.Dispose();

        private void CacheDbCarInfo()
        {
            // Some dealership labels have a name but no selectable GENERIC_CAR row.
            using (var cars = ExecuteQuery(@"SELECT g.RowId, n.Label, n.Name, v.VariationID
                FROM CAR_NAME_american n
                LEFT JOIN GENERIC_CAR g ON g.Label = n.Label
                LEFT JOIN CAR_VARIATION_american v ON v.Label = n.Label"))
            {
                while (cars.Read())
                {
                    var car = new CachedCar { Label = cars.GetString(1), Name = cars.GetString(2) };
                    _cachedCarsByLabel.Add(car.Label, car);
                    if (cars.IsDBNull(0))
                        continue;

                    _cachedCarsByCode.Add(cars.GetInt32(0), car);
                    if (!cars.IsDBNull(3))
                    {
                        var parts = cars.GetString(3).Split(':');
                        if (parts.Length == 2 && int.TryParse(parts[1], out int variationId))
                            car.VariationID = variationId;
                    }
                }
            }

            using (var colors = ExecuteQuery("SELECT RowId, VarOrder, ColorChip0 FROM VARIATIONamerican"))
            {
                while (colors.Read())
                    _cachedVariationColors.Add((colors.GetInt32(0), colors.GetInt32(1)), (uint)colors.GetInt32(2));
            }

            using (var races = ExecuteQuery("SELECT Label, _rowid_, CourseID FROM RACE"))
            {
                while (races.Read())
                {
                    _cachedRacesByLabel.Add(races.GetString(0), new CachedRace
                    {
                        RowId = races.GetInt32(1),
                        CourseId = int.Parse(races.GetString(2).Split(':')[1])
                    });
                }
            }

            using var courses = ExecuteQuery("SELECT RowId, Label FROM COURSE");
            while (courses.Read())
                _cachedCourseLabels.Add(courses.GetInt32(0), courses.GetString(1));
        }

        public string GetCarNameByLabel(string label) => _cachedCarsByLabel[label].Name;

        public (int RowID, int CourseID) GetRaceRowIndexByLabel(string label)
        {
            if (!_cachedRacesByLabel.TryGetValue(label, out CachedRace race))
                throw new InvalidDataException($"Race '{label}' not found in {FileName}.");

            return (race.RowId, race.CourseId);
        }

        public string GetCourseLabelByID(int id)
        {
            if (_cachedCourseLabels.TryGetValue(id, out string label))
                return label;
            else
                return $"Unknown course {id}";
        }

        public uint? GetVariationRGBOfCarLabel(string label, int varOrder)
        {
            int? variationRowId = GetVariationIdFromCarLabel(label);
            if (variationRowId is null)
                return null;

            if (_cachedVariationColors.TryGetValue((variationRowId.Value, varOrder + 1), out uint color))
                return color;

            return null;
        }

        public int? GetVariationIdFromCarLabel(string label)
        {
            if (_cachedCarsByLabel.TryGetValue(label, out CachedCar cachedCar))
                return cachedCar.VariationID;

            return null;
        }

        public List<string> GetAllRaceLabels()
        {
            var res = ExecuteQuery($"SELECT Label FROM RACE");

            List<string> strs = new List<string>();
            while (res.Read())
                strs.Add(res.GetString(0));
            return strs;
        }


        public string GetCarNameByCode(int code)
        {
            if (_cachedCarsByCode.TryGetValue(code, out CachedCar cachedCar))
                return cachedCar.Name;
            else
                return $"Unknown car {code}";
        }

        public string GetCarLabelByCode(int code)
        {
            if (_cachedCarsByCode.TryGetValue(code, out CachedCar cachedCar))
                return cachedCar.Label;
            else
                return $"Unknown car {code}";
        }

        public List<(int ID, string Label, string Name)> GetAllCarLabel_Code_Name()
        {
            using var res = ExecuteQuery("SELECT g.RowId, g.Label, cn.Name FROM GENERIC_CAR g JOIN CAR_NAME_american cn ON g.Label = cn.Label ORDER BY cn.Name");

            List<(int ID, string Label, string Name)> strs = new();
            while (res.Read())
                strs.Add((res.GetInt32(0), res.GetString(1), res.GetString(2)));

            return strs;
        }

        public List<int> GetAllCarCodes()
        {
            var res = ExecuteQuery($"SELECT RowId FROM GENERIC_CAR");

            List<int> ids = new();
            while (res.Read())
                ids.Add(res.GetInt32(0));
            return ids;
        }

        public List<(string Name, int ID)> GetVariationNameAndRGBOfCar(string label)
        {
            List<(string Name, int ID)> strs = new();

            int? variationRowId = GetVariationIdFromCarLabel(label);
            if (variationRowId is null)
                return strs;

            var res = ExecuteQuery($"SELECT Name, ColorChip0 FROM VARIATIONamerican WHERE RowId = \"{variationRowId}\" ORDER BY VarOrder");

            while (res.Read())
                strs.Add((res.GetString(0), res.GetInt32(1)));
            return strs;
        }

        public SQLiteDataReader ExecuteQuery(string query)
        {
            SQLiteCommand cmd = _sConn.CreateCommand();
            cmd.CommandText = query;

            return cmd.ExecuteReader();
        }
    }
}
