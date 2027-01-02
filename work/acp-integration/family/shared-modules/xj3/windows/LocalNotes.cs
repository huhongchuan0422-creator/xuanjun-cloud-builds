using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
 static string noteRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Xuanjun","Workspace","Notes");
 readonly DispatcherTimer noteTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
 FileStream noteLease;
 string notePath;
 byte[] noteEntropy;
 TextBlock noteStatus;
 string noteStatusKey;
 TextBox noteBox;
 bool dirtyNote;
 void ShowNoteStatus(string key){
  noteStatus=Text("",13);
  panel.Children.Add(noteStatus);
  SetNoteStatus(key);
 }
 void SetNoteStatus(string key){
  noteStatusKey=key;
  RefreshNoteLanguage();
 }
 void RefreshNoteLanguage(){
  if(noteStatus!=null)noteStatus.Text=Translate(noteStatusKey);
 }
 string ReadNote(string path){
  var contents=ProtectedData.Unprotect(File.ReadAllBytes(path),noteEntropy,DataProtectionScope.CurrentUser);
  try{return new UTF8Encoding(false,true).GetString(contents);}
  finally{Array.Clear(contents,0,contents.Length);}
 }
 void OpenNote(Feature f,TextBox box){
  ShowNoteStatus("笔记仅保存在这台电脑上");
  try{
   if(!System.Text.RegularExpressions.Regex.IsMatch(f.Revision,@"\A[a-f0-9]{64}\z")||f.Id!="notes")throw new InvalidDataException();
   Directory.CreateDirectory(noteRoot);
   notePath=Path.Combine(noteRoot,f.Revision+".bin");
   noteEntropy=Encoding.UTF8.GetBytes("xj-note-v1/"+f.Revision);
   noteLease=new FileStream(notePath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
   if(File.Exists(notePath)){
    box.Text=ReadNote(notePath);
    SetNoteStatus("已从本机恢复");
   }
   if(!File.Exists(notePath)&&File.Exists(notePath+".bak"))throw new InvalidDataException();
   noteBox=box;
   box.TextChanged+=NoteChanged;
   noteTimer.Tick+=NoteTick;
  }catch{
   box.IsReadOnly=true;
   SetNoteStatus("笔记正由其他窗口使用或文件无法读取。已保留原文件。");
   if(noteLease!=null&&File.Exists(notePath+".bak")){
    try{box.Text=ReadNote(notePath+".bak");SetNoteStatus("当前版本无法读取。已只读打开上次保存的备份，请复制内容。");}catch{}
   }
  }
 }
 void NoteChanged(object sender,TextChangedEventArgs e){
  dirtyNote=true;SetNoteStatus("正在保存到本机…");noteTimer.Stop();noteTimer.Start();
 }
 void NoteTick(object sender,EventArgs e){SaveNote();}
 bool SaveNote(){
  noteTimer.Stop();
  if(!dirtyNote||noteBox==null)return true;
  string tmp=notePath+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   var bytes=new UTF8Encoding(false,true).GetBytes(noteBox.Text);
   try{
    var data=ProtectedData.Protect(bytes,noteEntropy,DataProtectionScope.CurrentUser);
    using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     file.Write(data,0,data.Length);file.Flush(true);
    }
    if(File.Exists(notePath))File.Replace(tmp,notePath,notePath+".bak");
    else File.Move(tmp,notePath);
   }finally{Array.Clear(bytes,0,bytes.Length);}
   dirtyNote=false;SetNoteStatus("已加密保存到本机");return true;
  }catch{
   SetNoteStatus("本机保存失败，请检查磁盘空间和文件权限。");
   return false;
  }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}}
 }
 void CloseNote(){
  SaveNote();
  noteTimer.Tick-=NoteTick;
  if(noteBox!=null)noteBox.TextChanged-=NoteChanged;
  if(noteLease!=null)noteLease.Dispose();
  noteBox=null;noteLease=null;noteStatus=null;noteStatusKey=null;notePath=null;noteEntropy=null;dirtyNote=false;
 }
}
