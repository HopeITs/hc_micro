using MySql.Data.MySqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Text;

namespace MyWorkApplication.Classes
{
    public sealed class KoboLegacyContent
    {
        public DataTable Answers = new DataTable();
        public double? Profit;
        public string Indicators = "", Notes = "";
        public bool Complete;
    }

    internal static class KoboLegacyVisitContent
    {
        private static string Key(string value) { return KoboVisitResults.NormalizeQuestion(value); }

        // This is a wording equivalence, not a question ID or a position in a Kobo form.
        private static string QuestionKey(string value)
        {
            string key = Key(value);
            if (key == Key("هل لديك خطط مستقبلية تريد تحقيقها في المراحل المقبلة؟"))
                return Key("هل توجد خطط مستقبلية للمشروع ؟");
            return key;
        }

        public static KoboLegacyContent Build(string uid, string rawJson, string kind, DataTable lookup)
        {
            JObject data = KoboMonitoringImporter.ParseSubmission(rawJson);
            KoboLegacyContent result = new KoboLegacyContent();
            result.Answers.Columns.Add("Question_ID", typeof(int));
            result.Answers.Columns.Add("Answer_ID", typeof(int));
            result.Answers.Columns.Add("Notes", typeof(string));
            JObject definition = KoboVisitResults.Definition(uid);
            if (definition == null) throw new InvalidOperationException("Kobo form definition is unavailable; legacy answers were not guessed.");
            Dictionary<int, DataRow> mapped = new Dictionary<int, DataRow>();
            HashSet<int> ambiguous = new HashSet<int>(), expected = new HashSet<int>();
            foreach (DataRow row in lookup.Rows)
                if (row["Q_Type"].ToString().EndsWith(kind, StringComparison.Ordinal)) expected.Add(Convert.ToInt32(row["Q_ID"]));
            StringBuilder notes = new StringBuilder(), indicators = new StringBuilder();
            foreach (JObject field in definition["fields"])
            {
                string path = (string)field["path"], label = (string)field["label"], type = (string)field["type"];
                if (!KoboVisitResults.IsAssessmentQuestion(path, label)) continue;
                List<string> values = new List<string>();
                Read(data, path.Split('/'), 0, values);
                if (values.Count == 0) continue;
                List<string> display = new List<string>();
                foreach (string value in values) display.Add(Display(field, value));
                string text = string.Join(" | ", display);
                if (IsIndicator(label)) indicators.AppendLine(label + ": " + text);
                else notes.AppendLine(label + ": " + text);

                if (IsNetProfit(label) && (type == "integer" || type == "decimal") && values.Count == 1)
                {
                    double profit;
                    if (double.TryParse(values[0], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out profit) &&
                        !double.IsInfinity(profit) && !double.IsNaN(profit))
                    {
                        if (result.Profit.HasValue && result.Profit.Value != profit)
                            throw new InvalidOperationException("Conflicting net-profit responses require review.");
                        result.Profit = profit;
                    }
                }
                if (!type.StartsWith("select_one ", StringComparison.Ordinal) || (bool?)field["repeat"] == true || values.Count != 1) continue;
                string answer = Choice(field, values[0]);
                if (answer == null) continue;
                HashSet<int> questionIds = new HashSet<int>();
                List<DataRow> matches = new List<DataRow>();
                foreach (DataRow row in lookup.Rows)
                {
                    if (!row["Q_Type"].ToString().EndsWith(kind, StringComparison.Ordinal) || QuestionKey(row["Q_Name"].ToString()) != QuestionKey(label)) continue;
                    questionIds.Add(Convert.ToInt32(row["Q_ID"]));
                    if (Key(row["A_Name"].ToString()) == Key(answer)) matches.Add(row);
                }
                if (questionIds.Count != 1 || matches.Count != 1) continue;
                int question = Convert.ToInt32(matches[0]["Q_ID"]), answerId = Convert.ToInt32(matches[0]["A_ID"]);
                DataRow previous;
                if (mapped.TryGetValue(question, out previous) && Convert.ToInt32(previous["A_ID"]) != answerId) ambiguous.Add(question);
                mapped[question] = matches[0];
            }
            foreach (KeyValuePair<int, DataRow> match in mapped)
                if (!ambiguous.Contains(match.Key)) result.Answers.Rows.Add(match.Key, Convert.ToInt32(match.Value["A_ID"]), "");
            result.Complete = expected.Count > 0 && result.Answers.Rows.Count == expected.Count;
            result.Notes = notes.ToString().TrimEnd(); result.Indicators = indicators.ToString().TrimEnd();
            return result;
        }

        private static bool IsNetProfit(string label)
        {
            string key = Key(label);
            return key == Key("ما هو متوسط صافي الدخل الشهري خلال الفترة السابقة ؟") ||
                key == Key("ما هو متوسط صافي الدخل الشهري خلال ال الفترة السابقة ؟") ||
                key == Key("ما هو صافي الدخل الشهري خلال ال 6 اشهر الماضية؟");
        }

        private static bool IsIndicator(string label)
        {
            string key = Key(label);
            return key == Key("مؤشرات خاصة لاحظها فريق ال M&E") || key == Key("مؤشرات خاصة لاحظها الفريق") || key == Key("ملاحظات الفريق");
        }

        private static string Choice(JObject field, string code)
        {
            foreach (JObject choice in field["choices"])
                if ((string)choice["code"] == code) return (string)choice["label"];
            return null;
        }

        private static string Display(JObject field, string value)
        {
            string type = (string)field["type"];
            if (type.StartsWith("select_one ", StringComparison.Ordinal)) return Choice(field, value) ?? value;
            if (!type.StartsWith("select_multiple ", StringComparison.Ordinal)) return value;
            List<string> labels = new List<string>();
            foreach (string code in value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)) labels.Add(Choice(field, code) ?? code);
            return string.Join("، ", labels);
        }

        private static void Read(JToken token, string[] path, int position, List<string> values)
        {
            if (token == null || token.Type == JTokenType.Null) return;
            JArray array = token as JArray;
            if (array != null) { foreach (JToken child in array) Read(child, path, position, values); return; }
            if (position == path.Length) { if (!(token is JObject) && !string.IsNullOrWhiteSpace(token.ToString())) values.Add(token.ToString()); return; }
            JObject group = token as JObject;
            if (group == null) return;
            string remaining = string.Join("/", path, position, path.Length - position);
            JToken direct;
            if (group.TryGetValue(remaining, out direct)) Read(direct, path, path.Length, values);
            else Read(group[path[position]], path, position + 1, values);
        }

        private static DataTable StoredAnswers(MySqlConnection c, MySqlTransaction t, int visit)
        {
            return KoboMonitoringImporter.Query(c, t, "SELECT Question_ID,Answer_ID,Notes FROM mevisit_answer WHERE Visit_ID=@id ORDER BY Question_ID,Answer_ID,Notes FOR UPDATE", "@id", visit);
        }

        public static string Fingerprint(DataRow visit, DataTable answers)
        {
            JArray content = new JArray();
            foreach (string column in new[] { "Person_ID", "Number", "Kind", "Type", "Date", "Profit", "Ans1", "Ans2", "Indicators", "Notes", "Result" })
                content.Add(visit[column] == DBNull.Value ? JValue.CreateNull() : JToken.FromObject(visit[column]));
            List<string> rows = new List<string>();
            foreach (DataRow answer in answers.Rows)
                rows.Add(JsonConvert.SerializeObject(new object[] { answer["Question_ID"], answer["Answer_ID"], answer["Notes"] }));
            rows.Sort(StringComparer.Ordinal);
            foreach (string row in rows) content.Add(row);
            return KoboConflictPolicy.Hash(content.ToString(Formatting.None));
        }

        public static void ValidateExisting(MySqlConnection c, MySqlTransaction t, int visit, DataRow existing, DataTable identity)
        {
            DataTable answers = StoredAnswers(c, t, visit);
            string hash = identity.Rows.Count == 1 && identity.Columns.Contains("Legacy_Content_Hash") ? identity.Rows[0]["Legacy_Content_Hash"].ToString() : "";
            if (hash.Length > 0)
            {
                if (hash != Fingerprint(existing, answers)) throw new InvalidOperationException("Synced visit content was edited locally; automatic overwrite stopped.");
                return;
            }
            if (answers.Rows.Count > 0 || Convert.ToDouble(existing["Profit"]) != 0 || Convert.ToInt32(existing["Result"]) != 0)
                throw new InvalidOperationException("Existing visit has unverified legacy answers or financial values; review required.");
            foreach (string column in new[] { "Ans1", "Ans2", "Indicators", "Notes", "Type" })
                if (!string.IsNullOrEmpty(existing[column].ToString())) throw new InvalidOperationException("Existing visit has unverified legacy content; review required.");
        }

        public static void Save(MySqlConnection c, MySqlTransaction t, int submission, int visit, string uid, JObject data, string kind)
        {
            DataTable lookup = KoboMonitoringImporter.Query(c, t, @"SELECT q.ID Q_ID,q.Name Q_Name,q.Type Q_Type,a.ID A_ID,a.Name A_Name,a.Mark A_Mark
FROM mequestion q JOIN meanswer a ON a.Question_ID=q.ID");
            KoboLegacyContent content = Build(uid, data.ToString(Formatting.None), kind, lookup);
            int result = 0; bool complete = content.Complete && content.Profit.HasValue;
            if (complete)
            {
                foreach (DataRow answer in content.Answers.Rows)
                    foreach (DataRow candidate in lookup.Rows)
                        if (Convert.ToInt32(candidate["A_ID"]) == Convert.ToInt32(answer["Answer_ID"])) result += Convert.ToInt32(candidate["A_Mark"]);
                DataTable marks = KoboMonitoringImporter.Query(c, t, "SELECT Mark FROM meprofitmarks WHERE IsActive=1 AND Min<=@p AND Max>=@p", "@p", content.Profit.Value);
                if (marks.Rows.Count == 1) result += Convert.ToInt32(marks.Rows[0][0]); else { complete = false; result = 0; }
            }
            KoboMonitoringImporter.Write(c, t, "DELETE FROM mevisit_answer WHERE Visit_ID=@id", "@id", visit);
            foreach (DataRow answer in content.Answers.Rows)
                KoboMonitoringImporter.Write(c, t, "INSERT INTO mevisit_answer(Visit_ID,Question_ID,Answer_ID,Notes) VALUES(@v,@q,@a,@n)",
                    "@v", visit, "@q", answer["Question_ID"], "@a", answer["Answer_ID"], "@n", answer["Notes"]);
            KoboMonitoringImporter.Write(c, t, "UPDATE mevisit SET Profit=@p,Indicators=@i,Notes=@n,Result=@r WHERE ID=@id",
                "@id", visit, "@p", content.Profit ?? 0, "@i", content.Indicators, "@n", content.Notes, "@r", result);
            DataRow stored = KoboMonitoringImporter.Query(c, t, "SELECT * FROM mevisit WHERE ID=@id", "@id", visit).Rows[0];
            KoboMonitoringImporter.Write(c, t, @"UPDATE kobo_monitoring_record SET Legacy_Content_Hash=@h,Legacy_Profit_Known=@p,Legacy_Answers_Complete=@a WHERE Submission_ID=@s",
                "@s", submission, "@h", Fingerprint(stored, StoredAnswers(c, t, visit)), "@p", content.Profit.HasValue, "@a", complete);
        }
    }
}
