using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.Localization.Editor
{
 public sealed class LocalizationCatalogWindow:EditorWindow
 {
  private CatalogDocument doc;private ListView list;private Label status;private TextRow[] filtered;
  [MenuItem("Tools/RHK/Localization/Russian text and images")]
  public static void Open()=>GetWindow<LocalizationCatalogWindow>("RHK · Локализация");
  public void CreateGUI()
  {
   rootVisualElement.Clear();doc=LocalizationCatalogAuthoring.Read();
   var toolbar=new Toolbar();var search=new ToolbarSearchField();search.style.flexGrow=1;toolbar.Add(search);
   toolbar.Add(new ToolbarButton(()=>{try{LocalizationCatalogAuthoring.Save(doc);status.text="Сохранено. Unity обновляет сгенерированный каталог.";}catch(Exception e){status.text=e.Message;}}){text="Сохранить"});
   toolbar.Add(new ToolbarButton(()=>{LocalizationCatalogAuthoring.Regenerate();CreateGUI();}){text="Перечитать"});rootVisualElement.Add(toolbar);
   status=new Label("Только русский. Ключи стабильны; {0}, {1} — параметры, их сохраняем. Изображения — ниже списка.");status.style.whiteSpace=WhiteSpace.Normal;rootVisualElement.Add(status);
   list=new ListView();list.virtualizationMethod=CollectionVirtualizationMethod.FixedHeight;list.fixedItemHeight=118;list.style.flexGrow=1;list.selectionType=SelectionType.None;
   list.makeItem=()=>
   {
    var row=new VisualElement();row.style.paddingBottom=8;row.Add(new Label{name="key"});
    var field=new TextField{name="value",multiline=true};field.style.flexGrow=1;row.Add(field);var source=new Label{name="source"};source.style.fontSize=10;source.style.whiteSpace=WhiteSpace.Normal;row.Add(source);
    field.RegisterValueChangedCallback(e=>{if(row.userData is TextRow current){current.value=e.newValue;status.text="Есть несохранённые изменения.";}});return row;
   };
   list.bindItem=(row,index)=>{var entry=filtered[index];row.userData=entry;row.Q<Label>("key").text=entry.key;row.Q<TextField>("value").SetValueWithoutNotify(entry.value);row.Q<Label>("source").text=string.Join("; ",entry.sources??Array.Empty<string>());};
   rootVisualElement.Add(list);search.RegisterValueChangedCallback(e=>Filter(e.newValue));Filter("");
   var images=new Foldout{text="Локализованные изображения",value=false};var imageScroll=new ScrollView();imageScroll.style.maxHeight=200;images.Add(imageScroll);rootVisualElement.Add(images);
   foreach(var entry in doc.assets??Array.Empty<ImageRow>())
   {
    var row=new VisualElement();var key=new TextField("ID / слот"){value=entry.slot};key.RegisterValueChangedCallback(e=>entry.slot=e.newValue);row.Add(key);
    var profile=new TextField("Событийный профиль"){value=entry.profile};profile.RegisterValueChangedCallback(e=>entry.profile=e.newValue);row.Add(profile);
    var resource=new TextField("Путь Resources"){value=entry.resourcePath};resource.RegisterValueChangedCallback(e=>entry.resourcePath=e.newValue);row.Add(resource);
    var preview=new Image{image=Resources.Load<Texture2D>(entry.resourcePath),scaleMode=ScaleMode.ScaleToFit};preview.style.height=60;row.Add(preview);imageScroll.Add(row);
   }
  }
  private void Filter(string query){filtered=doc.strings.Where(x=>string.IsNullOrEmpty(query)||x.key.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||x.value.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();list.itemsSource=filtered;list.Rebuild();}
 }
}
