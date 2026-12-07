using System;
using System.Reflection;
var asm=Assembly.Load("Avalonia.Win32");
var t=asm.GetType("Avalonia.Win32.Win32Platform");
if(t==null){Console.WriteLine("no type");return;}
var p=t.GetProperty("Handle",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance);
Console.WriteLine("Handle static="+(p?.GetMethod?.IsStatic)+" type="+p?.PropertyType);
var inst=t.GetField("s_instance",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
Console.WriteLine("s_instance="+inst?.FieldType+" static="+inst?.IsStatic);
