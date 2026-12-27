using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;
using System.Text;
using static Theme;

// One modeless guide for both panels. All pages are stored in the executable.
sealed class Tutorial:Form {
 static Tutorial current;
 public static void Open(PanelWindow parent){
  if(current==null||current.IsDisposed)current=new Tutorial();
  var guide=current;
  if(guide.WindowState==FormWindowState.Minimized)guide.WindowState=FormWindowState.Normal;
  if(!guide.Visible){
   var area=Screen.FromControl(parent).WorkingArea;
   guide.Size=new Size(Math.Min(guide.Width,area.Width),Math.Min(guide.Height,area.Height));
   guide.Location=new Point(area.Left+(area.Width-guide.Width)/2,area.Top+(area.Height-guide.Height)/2);
   guide.Show(parent);
  }else if(guide.Owner!=parent)guide.Owner=parent;
  guide.TopMost=parent.TopMost;
  guide.Go(parent is PreviewWall?7:parent is App&&((App)parent).Learning?5:0);
  guide.Activate();
 }
 readonly ListBox contents=new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=36,BackColor=Header,Font=Regular,AccessibleName="Rubriques"};
 readonly TextBox query=new TextBox{BorderStyle=BorderStyle.None,BackColor=Tile,ForeColor=White,Font=Regular,AccessibleName="Rechercher dans le tuto"};
 readonly RichTextBox body=new RichTextBox{ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Bg,ForeColor=White,Font=Regular,DetectUrls=false,ScrollBars=RichTextBoxScrollBars.Vertical,AccessibleName="Instructions",TabStop=true};
 readonly Label heading=new Label{ForeColor=White,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
 readonly Label mark=new Label{BackColor=Header,ForeColor=Mint,Font=Bold,Text="DASHBOARD    /    TUTO",TextAlign=ContentAlignment.MiddleLeft};
 readonly Font titleFont=new Font("Segoe UI",16,FontStyle.Bold);
 readonly Button back=Nav("‹"),next=Nav("Suivant  ›"),clear=Nav("×");
 static Button Nav(string text){
  var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Font=Bold,BackColor=Tile,ForeColor=White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;return b;
 }
 readonly string[] pages={"Premiers pas","Toutes les touches","Sélection et panneaux","Commandes perso","Couleurs et palettes","MIDI Learn","Groupes MIDI","Previews et sources","Cadrage et formes","Fenêtres et aimants","Presets et sauvegarde","Dépannage"};
 readonly List<List<string>> data=new List<List<string>>();
 const string keyList=@"#Dashboard
F1|Ouvrir le tuto depuis Dashboard ou Previews
Ctrl + F|Rechercher un panneau
Ctrl + B|Masquer ou afficher la liste de gauche
Ctrl + P|Ouvrir la pipette
Ctrl + L|Activer ou quitter MIDI Learn
Ctrl + Maj + M|Ouvrir la matrice de previews
Ctrl + S|Enregistrer un preset Dashboard
G  /  Ctrl + G|Grouper directement ou choisir le nom
Ctrl + M|Activer ou désactiver l’aimant des panneaux
Ctrl + A|Sélectionner tous les panneaux
Ctrl + clic|Ajouter ou retirer un élément de la sélection
Maj + clic|Sélectionner une plage dans la liste
Double-clic sur un titre|Renommer le panneau
Clic droit sur une commande perso|Renommer ou retirer la commande
Entrée|Valider un nom ou confirmer dans la pipette
Suppr|Fermer la sélection ou délier en mode MIDI
Échap|Quitter le mapping, annuler un geste ou désélectionner
Maj + glisser|Régler finement une valeur
Ctrl + molette|Zoomer sur le plan de travail
Bouton Retour de la souris + molette|Même zoom sans le clavier
Ctrl + Maj + molette|Redimensionner les panneaux sélectionnés
Ctrl + 0|Revenir à 100 % dans Dashboard
Ctrl + 1|Cadrer tous les panneaux
Molette enfoncée|Glisser pour déplacer la vue
Espace + glisser|Déplacer la vue quand le plan a le focus
#Matrice de previews
Clic droit|Choisir la source ou changer la superposition
Ctrl + D|Dupliquer la preview sélectionnée
Suppr|Retirer la preview de la matrice
Flèches|Déplacer finement le cadre
Alt + glisser un bord|Rogner ou récupérer un bord ou un coin
Alt + 0|Annuler le rognage
Ctrl + molette|Zoomer dans l’image
Bouton Retour de la souris + molette|Zoomer dans la preview sous le curseur
Ctrl + glisser|Déplacer l’image dans son cadre
Ctrl + 0|Réinitialiser le zoom de l’image
Maj + molette|Faire pivoter la preview
Molette|Zoomer dans la matrice entière
Molette enfoncée|Glisser pour déplacer la matrice
F  /  0|Tout cadrer ou réinitialiser la vue de la matrice
Tab|Masquer ou afficher les outils
F11  /  Échap|Basculer en plein écran ou revenir à l’édition
#Gestion des fenêtres
Ctrl + T|Épingler ou détacher la fenêtre active
Ctrl + Maj + B|Afficher ou masquer la bordure Windows
Ctrl + Alt + F10|Dégager la barre des tâches ou revenir au bord
Alt pendant le geste|Ignorer l’aimantation des fenêtres ou panneaux
Clic maintenu sur le fond|Attendre un quart de seconde puis glisser la fenêtre
#Dans le tuto
Ctrl + F|Rechercher dans toutes les rubriques
Échap|Effacer la recherche puis fermer le tuto";
 void LoadPages(){
  foreach(string page in pages)data.Add(new List<string>());
  data[0].AddRange(new[]{"#Ta première configuration","01   Connecte Arena|Active le serveur web dans les préférences d’Arena. Le voyant Arena devient turquoise quand la connexion est établie.","02   Ouvre tes panneaux|Clique sur Composition ou glisse des layers depuis la liste. Déplace un panneau par son titre.","03   Ajoute un effet|Clique sur + Perso puis sur Pipette. Recherche un paramètre et clique dessus pour le placer dans le panneau.","04   Branche ton contrôleur|Ouvre MIDI, choisis ton entrée, clique sur une commande puis bouge un potard. Clique sur Terminer pour tester.","05   Ajoute une preview|Clique sur Previews puis sur + Écran. Choisis une source et utilise Ajuster pour cadrer son contenu.","06   Retrouve ta disposition|Elle est enregistrée automatiquement. Pour conserver aussi les effets dans la composition, ferme Dashboard avant Arena.","#Connexion locale"});
  data[1].AddRange(keyList.Split('\n').Select(x=>x.Trim()));
  data[11].AddRange(new[]{"#Vérifications rapides","Arena reste hors ligne|Vérifie le serveur web et le port dans Arena. Dans Dashboard, clique sur Auto et saisis 0 pour rétablir la détection.","La preview est noire|Vérifie que la source joue un clip. Clique sur Actualiser, puis vérifie la présence de Dash Preview dans les effets. Ajuster conserve le cadre si l’image est vide.","Un potard ne répond pas|Quitte MIDI Learn. Vérifie l’entrée, le canal, le groupe actif et la présence du panneau dans le plan de travail.","Deux paramètres bougent ensemble|Dans Groupes, ouvre le sous-menu du groupe et clique sur Suspendre le lien. Vérifie aussi si le même CC a été attribué deux fois.","Un panneau a disparu|Appuie sur Ctrl + 1 pour tout cadrer. Si le panneau est fermé, clique sur son nom dans la liste. Vérifie la composition et le deck.","La barre des tâches recouvre les boutons|Utilise Ctrl + Alt + F10. Si le raccourci est occupé, utilise Fenêtre → Barre des tâches."});
  string[] names={"DASHBOARD  /","SAUVEGARDE AUTOMATIQUE","FENÊTRES AU-DESSUS","CADRAGE DES PREVIEWS","MATRICE DE PREVIEWS","SOURCES DIRECTES","PLACEMENT","PANNEAUX PERSO","COULEURS ET PALETTES","COMMANDES","PROFILS MIDI","MIDI LEARN","ZOOM ET TAILLE","SÉLECTION ET GLISSER","PANNEAUX","GROUPES DE CONTRÔLE","PRESETS"};
  int[] order={0,10,9,8,7,7,8,3,4,3,6,5,2,2,2,6,10};
  string[] titles={"","Sauvegarde automatique","Placement des fenêtres","Zoom et rognage","Ouvrir la matrice","Choisir une source","Placement et formes","Pipette et effets","Roue des couleurs et Colorize","Modifier une commande","Changer de profil avec un pad","Mapper un contrôleur","Zoom et taille","Sélection et glisser-déposer","Organiser les panneaux","Lier les commandes","Sauvegarder et rappeler un preset"};
  using(var reader=new StreamReader(typeof(Tutorial).Assembly.GetManifestResourceStream("Guide.txt"),Encoding.UTF8)){
   string line;int page=0;bool fresh=true;
   while((line=reader.ReadLine())!=null){
    line=line.Trim();
    if(line.Length==0){fresh=true;continue;}
    int index=Array.FindIndex(names,n=>line.StartsWith(n,StringComparison.Ordinal));
    if(index>=0){page=order[index];fresh=true;if(index>0)data[page].Add("#"+titles[index]);continue;}
    var rows=data[page];
    if(fresh||line.StartsWith("•"))rows.Add(line.TrimStart('•',' '));
    else rows[rows.Count-1]+=" "+line;
    fresh=false;
   }
  }
 }

 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,EntryPoint="SendMessageW")]
 static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,string value);
 public Tutorial(){
  LoadPages();
  Text="Dashboard   /   Tuto et raccourcis";BackColor=Bg;ForeColor=White;Font=Regular;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);StartPosition=FormStartPosition.Manual;
  AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(572,390);ClientSize=new Size(885,625);
  heading.Font=titleFont;next.ForeColor=Mint;clear.AccessibleName="Effacer la recherche";back.AccessibleName="Rubrique précédente";
  Controls.AddRange(new Control[]{contents,mark,query,heading,body,back,next,clear});
  contents.Items.AddRange(pages);
  contents.DrawItem+=(s,e)=>{
   if(e.Index<0)return;
   var r=e.Bounds;bool on=(e.State&DrawItemState.Selected)!=0;
   Rect(e.Graphics,on?Color.FromArgb(36,78,67):Header,r.X,r.Y,r.Width,r.Height);
   if(on)Rect(e.Graphics,Mint,0,r.Y,3,r.Height);
   Txt(e.Graphics,(e.Index+1).ToString("00"),12,r.Y,23,r.Height,on?Mint:Dim,Mini);
   Txt(e.Graphics,pages[e.Index],38,r.Y,r.Width-39,r.Height,on?Mint:White,Mini);
   e.DrawFocusRectangle();
  };
  contents.SelectedIndexChanged+=(s,e)=>{if(contents.SelectedIndex>=0){query.Clear();Render();}};
  query.TextChanged+=(s,e)=>{if(query.Text.Length>0)contents.SelectedIndex=-1;else if(contents.SelectedIndex<0)contents.SelectedIndex=last;Render();};
  query.HandleCreated+=(s,e)=>SendMessage(query.Handle,0x1501,(IntPtr)1,"Rechercher     Ctrl + F");
  clear.Click+=(s,e)=>{query.Clear();query.Focus();};
  back.Click+=(s,e)=>Go(query.Text.Length>0?last:last-1);next.Click+=(s,e)=>Go(query.Text.Length>0?last:last+1);
  Resize+=(s,e)=>Arrange();Arrange();Go(0);
 }
 int last;
 void Go(int index){
  query.Clear();contents.SelectedIndex=Math.Max(0,Math.Min(pages.Length-1,index));Render();
 }
 void Arrange(){
  int w=ClientSize.Width,h=ClientSize.Height;
  mark.SetBounds(14,8,186,42);contents.SetBounds(0,60,205,h-60);
  query.SetBounds(237,20,w-305,24);clear.SetBounds(w-60,13,35,32);
  heading.SetBounds(229,72,w-240,42);body.SetBounds(231,126,w-246,Math.Max(60,h-187));
  back.SetBounds(230,h-46,45,33);next.SetBounds(w-149,h-46,126,33);
  Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  int w=ClientSize.Width,h=ClientSize.Height;
  Rect(e.Graphics,Header,0,0,w,60);Rect(e.Graphics,Tile,229,13,w-254,32);
  Rect(e.Graphics,Tile,229,h-56,w-252,1);
 }
 static string Clean(string s){
  var b=new StringBuilder();
  foreach(char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
   if(char.IsLetterOrDigit(c))b.Append(c);
  return b.ToString();
 }
 void Append(string text,Font font,Color color){
  body.Select(body.TextLength,0);body.SelectionColor=color;body.SelectionFont=font;body.AppendText(text);
 }
 void Row(string line,bool keys){
  if(line.StartsWith("#")){Append(line.Substring(1)+"\n\n",Bold,Mint);return;}
  int sep=line.IndexOf('|');
  if(sep>0){
   Append(line.Substring(0,sep),Bold,keys?Mint:White);
   Append((keys?"    ·    ":"\n")+line.Substring(sep+1)+(keys?"\n":"\n\n"),Regular,keys?White:Dim);
  }else Append(line+"\n\n",Regular,White);
 }
 void Render(){
  if(contents.SelectedIndex>=0)last=contents.SelectedIndex;
  var terms=query.Text.Split(new[]{' ','+'},StringSplitOptions.RemoveEmptyEntries).Select(Clean).Where(t=>t.Length>0).ToArray();
  bool search=terms.Length>0;
  bool combo=terms.Length>1&&new[]{"ctrl","alt","maj"}.Contains(terms[0]);
  string chord=String.Concat(terms);
  bool live=body.IsHandleCreated;
  if(live)SendMessage(body.Handle,11,IntPtr.Zero,null);
  try{
   body.Clear();int count=0;
   for(int i=0;i<pages.Length;i++){
    if(!search&&i!=last)continue;
    bool first=true;string section="";
    foreach(string row in data[i]){
     if(search){
      if(row.StartsWith("#")){section=row;continue;}
      string text=Clean(pages[i]+" "+section+" "+row);
      if(combo?!Clean(row).Contains(chord):!terms.All(t=>text.Contains(t)))continue;
      if(first){Append((count==0?"":"\n")+pages[i]+"\n\n",Bold,Mint);first=false;}
      count++;
     }
     Row(row,i==1);
    }
   }
   if(search&&count==0)Append("Essaie « rognage », « MIDI », « Ctrl + D » ou « aimant ».",Regular,Dim);
   heading.Text=search?(count==0?"Aucun résultat":count+" résultat"+(count==1?"":"s")):pages[last];
   back.Enabled=search||last>0;next.Enabled=search||last<pages.Length-1;
   next.Text=search?"Retour au guide":"Suivant  ›";
   clear.Visible=query.Text.Length>0;
   body.Select(0,0);body.ScrollToCaret();
  }finally{if(live){SendMessage(body.Handle,11,(IntPtr)1,null);body.Invalidate();}}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  if(key==(Keys.Control|Keys.F)){query.Focus();query.SelectAll();return true;}
  if(key==Keys.Escape){if(query.Text.Length>0)query.Clear();else Close();return true;}
  if(key==Keys.F1){Go(1);return true;}
  return base.ProcessCmdKey(ref m,key);
 }
 protected override void Dispose(bool disposing){
  if(disposing){titleFont.Dispose();if(current==this)current=null;}
  base.Dispose(disposing);
 }
}



