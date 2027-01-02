using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

sealed class DesktopLocaleCatalog {
 readonly Dictionary<string,Dictionary<string,string>> byLocale;
 readonly HashSet<string> keys;

 public DesktopLocaleCatalog(string text){
  var rows=text.Replace("\r","").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)
   .Select(line=>line.Split('|')).ToArray();
  if(rows.Length<2||rows[0][0]!="locale")throw new FormatException("Missing desktop locale header");
  var sources=rows[0].Skip(1).ToArray();
  keys=new HashSet<string>(sources,StringComparer.Ordinal);
  if(keys.Count!=sources.Length||sources.Any(String.IsNullOrWhiteSpace))
   throw new FormatException("Duplicate or empty desktop locale key");
  var sourceTokens=sources.Select(FormatTokens).ToArray();
  byLocale=new Dictionary<string,Dictionary<string,string>>(StringComparer.Ordinal);
  foreach(var row in rows.Skip(1)){
   if(row.Length!=sources.Length+1||row.Any(String.IsNullOrWhiteSpace))
    throw new FormatException("Incomplete desktop locale: "+row[0]);
   var copy=new Dictionary<string,string>(StringComparer.Ordinal);
   for(int i=0;i<sources.Length;i++){
    if(!sourceTokens[i].SequenceEqual(FormatTokens(row[i+1])))
     throw new FormatException("Invalid desktop locale placeholders: "+row[0]);
    copy.Add(sources[i],row[i+1]);
   }
   byLocale.Add(row[0],copy);
  }
 }

 internal static string[] FormatTokens(string value){
  return Regex.Matches(value,@"\{\d+[^{}]*\}").Cast<Match>()
   .Select(token=>token.Value).OrderBy(token=>token,StringComparer.Ordinal).ToArray();
 }

 public bool Covers(IEnumerable<string> locales){
  return byLocale.Keys.OrderBy(locale=>locale,StringComparer.Ordinal)
   .SequenceEqual(locales.OrderBy(locale=>locale,StringComparer.Ordinal));
 }

 public bool TryResolve(string locale,string key,out string value){
  value=null;
  Dictionary<string,string> copy;
  return keys.Contains(key)&&byLocale.TryGetValue(locale,out copy)&&copy.TryGetValue(key,out value);
 }
}
