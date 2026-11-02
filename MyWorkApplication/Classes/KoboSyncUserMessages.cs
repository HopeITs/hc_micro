using System;

namespace MyWorkApplication.Classes
{
    public static class KoboSyncUserMessages
    {
        public static string MissingProject(int project, string database)
        {
            string governorate;
            switch (database)
            {
                case "hcsyria_micro": governorate="حلب"; break;
                case "hcsyria_micro_d": governorate="دمشق"; break;
                case "hcsyria_micro_h": governorate="حمص"; break;
                case "hcsyria_micro_l": governorate="اللاذقية"; break;
                case "hcsyria_micro_w": governorate="وادي النصارى"; break;
                default: governorate=database; break;
            }
            return "رقم المشروع " + project + " الموجود في استمارة كوبو غير موجود في قاعدة بيانات " + governorate +
                ". يرجى التحقق من رقم المشروع والمحافظة أو إضافة المشروع الصحيح في البرنامج، ثم إعادة المزامنة. لم تحفظ الزيارة.";
        }

        public static string ImportError(System.Data.DataRow source, Exception error)
        {
            string text=error.Message;
            if (!System.Text.RegularExpressions.Regex.IsMatch(text,"[\\u0600-\\u06ff]"))
            {
                if (text.IndexOf("manually edited",StringComparison.OrdinalIgnoreCase)>=0 || text.IndexOf("edited locally",StringComparison.OrdinalIgnoreCase)>=0)
                    text="الزيارة محفوظة في البرنامج وبها تعديلات يدوية. لم نستبدلها ببيانات كوبو حفاظاً على التعديلات. يرجى مراجعة مسؤول النظام.";
                else if (text.IndexOf("project number",StringComparison.OrdinalIgnoreCase)>=0)
                    text="رقم المشروع في استمارة كوبو مفقود أو غير صالح. صحح الرقم في كوبو ثم أعد المزامنة.";
                else if (text.StartsWith("Invalid Kobo visit date",StringComparison.Ordinal) || text.StartsWith("Missing Kobo visit date",StringComparison.Ordinal))
                    text="تاريخ الزيارة في استمارة كوبو مفقود أو غير صالح. صحح التاريخ ثم أعد المزامنة؛ لم يتم استخدام تاريخ اليوم بدلاً منه.";
                else if (text.StartsWith("Unknown or missing Kobo monitoring stage",StringComparison.Ordinal))
                    text="رقم زيارة المتابعة في كوبو مفقود أو غير معروف. تحقق من مرحلة الزيارة ثم أعد المزامنة.";
                else
                    text="تعذر حفظ الزيارة بسبب مشكلة في البيانات أو قاعدة البيانات. يرجى مراجعة مسؤول النظام؛ التفاصيل التقنية محفوظة في سجل المزامنة.";
            }
            return "سجل المزامنة " + source["ID"] + " | سجل كوبو " + source["Kobo_Submission_ID"] + ": " + text;
        }

        public static string ErrorDetails(string messages)
        {
            if (string.IsNullOrWhiteSpace(messages)) return "";
            string[] lines=messages.Split(new string[]{Environment.NewLine},StringSplitOptions.RemoveEmptyEntries);
            string text="\r\n\r\nتفاصيل الحالات:\r\n";
            for(int i=0;i<Math.Min(5,lines.Length);i++) text+=lines[i]+Environment.NewLine;
            if(lines.Length>5) text+="توجد حالات أخرى. تفاصيل جميع الحالات محفوظة في kobo_submission ضمن Error_Message.";
            return text;
        }

        public static string Conflict(string visit, string existing, string incoming, string state)
        {
            if(state=="resolved") return "تم حسم هذا التعارض. يمكنك الاطلاع على القرار واسم المستخدم وتاريخه من سجل القرارات.";
            if(state=="stale") return "تغيرت بيانات إحدى الاستمارتين بعد المراجعة السابقة. قارن البيانات الحالية مجدداً قبل اعتماد القرار؛ لم يُنفذ استبدال تلقائي.";
            if(state=="blocked") return "تعذر تطبيق القرار بسبب تغير ارتباط الزيارة أو وجود تعديلات تحتاج فحصاً. لم يُنفذ استبدال تلقائي؛ يرجى مراجعة مسؤول النظام.";
            if(state=="approved") return "تم حفظ القرار، لكن تطبيقه لم يكتمل. لم يُعتمد الاستبدال تلقائياً؛ يرجى مراجعة مسؤول النظام لفحص سبب التعذر.";
            if(state=="deferred") return "تم تأجيل القرار بشأن الاستمارة " + incoming + ". لم تُضف زيارة أخرى ولم تُستبدل بيانات الزيارة الحالية.";
            return "يوجد تعارض محتمل وفق ربط المشروع والشخص المسجل ومرحلة الزيارة وتاريخها؛ هذا الربط لا يثبت أن الاسمين في كوبو للشخص نفسه. الزيارة الحالية " + visit +
                " مرتبطة بالاستمارة " + existing + "، والاستمارة الواردة " + incoming +
                " قد تكون تصحيحاً أو زيارة أخرى أو مرتبطة بمستفيد غير صحيح. تحقق من اسم المستفيد ورقم المشروع أولاً؛ لم تُستبدل البيانات تلقائياً.";
        }

        public static string Summary(int errors,int conflicts)
        {
            errors=Math.Max(0,errors); conflicts=Math.Max(0,Math.Min(errors,conflicts));
            string message="انتهت عملية المزامنة، لكن " + errors + " حالة تحتاج إلى متابعة.";
            if(conflicts>0)
                message+="\r\n\r\nتعارضات بين زيارات متشابهة: " + conflicts +
                    ". تعذر اعتماد أحدث استمارة تلقائياً بسبب بيانات أو ارتباطات تحتاج فحص مسؤول النظام. لم يتم استبدال زيارة يدوية.";
            int other=errors-conflicts;
            if(other>0)
                message+="\r\n\r\nحالات أخرى لم تكتمل: " + other +
                    ". لحالات اسم المستفيد غير المطابق، افتح «مطابقة المستفيدين». أما أخطاء المشروع أو الاتصال أو تعديل الزيارة يدوياً فتحتاج مراجعة مسؤول النظام؛ لا يمكن حل جميع الحالات باختيار شخص.";
            return message;
        }
    }
}
