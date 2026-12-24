// Test build only (build.py test): opens the menus and prints what is unlocked. Never shipped.
using System.Linq;using System.Threading.Tasks;using System.Collections.Generic;using Godot;using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;using MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary;
using MegaCrit.Sts2.Core.Models;using MegaCrit.Sts2.Core.Saves;using MegaCrit.Sts2.Core.Unlocks;using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;using MegaCrit.Sts2.Core.Models.Characters;
namespace LauncherOptions;
[HarmonyPatch(typeof(NMainMenu),"_Ready")]
static class Check{
 static bool ran;static string dir;
 static void Log(string s)=>GD.Print("LCHK ",s);
 static async Task Wait(double t)=>await NGame.Instance.ToSignal(NGame.Instance.GetTree().CreateTimer(t),SceneTreeTimer.SignalName.Timeout);
 static async Task Snap(string n){await Wait(.3);await NGame.Instance.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var im=NGame.Instance.GetViewport().GetTexture().GetImage();im.SavePng(dir+"/"+n+".png");}
 static void Postfix(){if(ran||!OS.GetCmdlineUserArgs().Contains("launcher-check"))return;ran=true;dir=OS.GetCmdlineUserArgs().Last();_=Go();}
 static T F<T>(object o,string n)=>(T)AccessTools.Field(o.GetType(),n).GetValue(o);
 static async Task Go(){
  try{await Wait(1.5);var p=SaveManager.Instance.Progress;string before=Saved(p);var u=SaveManager.Instance.GenerateUnlockStateFromProgress();
   Log("characters "+u.Characters.Count()+" of "+ModelDb.AllCharacters.Count()+" epochs "+u.EpochUnlockCount()+" relics "+u.Relics.Count()+" cards "+ModelDb.AllCardPools.SelectMany(x=>x.GetUnlockedCards(u,default)).Count()+" seen "+p.DiscoveredCards.Count);
   var st=NGame.Instance.MainMenu.SubmenuStack;var sp=st.PushSubmenuType<NSingleplayerSubmenu>();await Wait(.6);
   Log("modes "+string.Join(" ",new[]{"_dailyButton","_blitzButton","_customButton","_dreadButton"}.Select(n=>n+"="+F<NSubmenuButton>(sp,n).IsEnabled)));await Snap("modes");
   var cs=st.GetSubmenuType<NCharacterSelectScreen>();cs.InitializeSingleplayer();st.Push(cs);await Wait(1);
   var lobby=F<StartRunLobby>(cs,"_lobby");
   foreach(var b in cs.FindChildren("*","",true,false).OfType<NCharacterSelectButton>()){if(b.IsLocked||b.IsRandom){Log("button "+b.Character.Id+" locked="+b.IsLocked);continue;}b.Select();await Wait(.3);Log("ascension "+b.Character.Id+" max="+lobby.MaxAscension);}
   await Snap("select");st.Pop();await Wait(.4);
   st.PushSubmenuType<NCardLibrary>();await Wait(1.5);await Snap("library");st.Pop();await Wait(.3);
   Log("save data unchanged "+(before==Saved(p)));Log("FINISHED");}
  catch(System.Exception e){Log("FAILED "+e);}
  NGame.Instance.GetTree().Quit();}
 static string Saved(ProgressState p){var s=p.ToSerializable();return s.DiscoveredCards.Count+"/"+s.DiscoveredRelics.Count+"/"+s.DiscoveredPotions.Count+"/"+s.Epochs.Count+"/"+s.MaxMultiplayerAscension+"/"+s.MaxBlitzAscension+"/"+string.Join(",",s.CharStats.Select(c=>c.Id+":"+c.MaxAscension).Where(x=>!x.EndsWith(":0")));}
}
