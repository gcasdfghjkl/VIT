using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        static void CheckAuthorBridges(Universe atlas)
        {
            var seed=AuthorBridges.Embedded(atlas);
            var input=File.ReadAllText("JumpBridges.txt");
            Check(seed.Count>0 && seed.Count==Routes.Parse(atlas,input).Count && AuthorBridges.Hash(input)==seed.Sha256,"author list agrees with distribution");
            Check(AuthorBridges.Hash("\uFEFF"+seed.Text.Replace("\n","\r\n"))==seed.Sha256,"bridge hash normalized across git checkouts");
            Check(seed.Accepts(seed.Stamp-1,"older") && seed.Accepts(seed.Stamp,seed.Sha256) && !seed.Accepts(seed.Stamp+1,"newer") && !seed.Accepts(seed.Stamp,"conflict"),"author update rejects rollback and fork");
            Check(AuthorBridges.Managed(null,"",seed.Sha256) && AuthorBridges.Managed(seed.Sha256,"",seed.Sha256) && AuthorBridges.Managed("prior","prior",seed.Sha256) && !AuthorBridges.Managed("edited","prior",seed.Sha256),"manage only known lists");
            bool rejected=false;
            try{AuthorBridges.Parse(atlas,File.ReadAllText("JumpBridges.json").Replace(seed.Sha256,new string('0',64)));}catch(FormatException){rejected=true;}
            Check(rejected,"reject tampered author payload");
            var file=Path.Combine("check","author-"+Guid.NewGuid().ToString("N")+".txt");
            Check(seed.Install(file,null)==null && AuthorBridges.LocalHash(file)==seed.Sha256,"bootstrap missing list");
            string edited="Tama Jita\n# my edit";File.WriteAllText(file,edited);
            rejected=false;try{seed.Install(file,seed.Sha256);}catch(IOException){rejected=true;}
            Check(rejected && File.ReadAllText(file)==edited,"protect concurrent edits");
            var backup=seed.Install(file,AuthorBridges.Hash(edited));
            Check(File.ReadAllText(Path.Combine("check",backup))==edited && AuthorBridges.LocalHash(file)==seed.Sha256,"keep original on explicit replacement");
        }
    }
}
