from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=root/'Assets/Game/Scripts/RushCarry.cs'
s=p.read_text(encoding='utf-8')
if 'public Foraging.Character.HeroHandRig[] CharacterHands' in s:
    raise SystemExit('Hero code is already installed')
a=s.index('        void BuildHands() {')
b=s.index('        void SyncCarry() {',a)
replacement='''        Foraging.Character.HeroHandRig[] heroHands=new Foraging.Character.HeroHandRig[2];
        public Foraging.Character.HeroHandRig[] CharacterHands=>heroHands;
        public Foraging.Character.HeroBodyRig CharacterBody { get;private set; }
        public bool CharacterCaptureMode { get;set; }
        Vector3 visualLastPosition;float visualLastSpeed,visualLastYaw;
        void BuildHands() {
            var resources=Resources.Load<Foraging.Character.HeroResources>("HeroResources");
            if(!resources)throw new System.InvalidOperationException("Character remaster resources missing. Run HeroAuthor.Create first.");
            for(int hand=0;hand<2;hand++) {
                float side=hand==0?-1:1;
                var instance=Instantiate(hand==0?resources.leftArm:resources.rightArm,view.transform,false);
                instance.name=hand==0?"Left hand":"Right hand";var root=instance.transform;
                root.localPosition=new Vector3(side*.34f,-.08f,.75f);root.localEulerAngles=new Vector3(-12,0,side*-7);hands[hand]=root;
                var rig=instance.GetComponent<Foraging.Character.HeroHandRig>();heroHands[hand]=rig;
                for(int f=0;f<5;f++) {
                    fingerRoots[hand,f]=rig.joints[f*3];
                    var marker=fingerRoots[hand,f].gameObject.AddComponent<FingerMarker>();marker.hand=hand;marker.finger=f;
                    var hit=fingerRoots[hand,f].gameObject.AddComponent<BoxCollider>();hit.isTrigger=true;hit.center=new Vector3(0,.015f,0);hit.size=new Vector3(.023f,.032f,.027f);
                }
                root.gameObject.SetActive(false);
            }
            CharacterBody=Instantiate(resources.fullBody,player,false).GetComponent<Foraging.Character.HeroBodyRig>();
            CharacterBody.name="Rigged protagonist shadow";CharacterBody.ShadowOnly();visualLastPosition=player.position;visualLastYaw=player.eulerAngles.y;
        }
        Vector3 FingerPoint(int hand,int finger)=>heroHands[Mathf.Clamp(hand,0,1)].sockets[Mathf.Clamp(finger,0,4)].position;
'''
s=s[:a]+replacement+s[b:]
old='''        void UpdateHandVisibility(){for(int i=0;i<2;i++)hands[i].gameObject.SetActive(phase=="playing"&&(model.held.Any(b=>b.hand==i)||(IsRack&&(selectedHand==i||hoverHand==i))));}'''
new='''        void UpdateHandVisibility(){
            for(int i=0;i<2;i++) {
                bool visible=phase=="playing"&&(CharacterCaptureMode||model.held.Any(b=>b.hand==i)||(IsRack&&(selectedHand==i||hoverHand==i)));
                hands[i].gameObject.SetActive(visible);var rig=heroHands[i];rig.Grip(-1,-1);
                foreach(var bag in model.held.Where(b=>b.hand==i)){rig.curl[bag.fingerA]=1;rig.curl[bag.fingerB]=1;}
                if(IsRack&&draft!=null&&selectedHand==i){if(draftA>=0)rig.curl[draftA]=1;if(draftB>=0)rig.curl[draftB]=1;}
                var bodyHand=i==0?CharacterBody.leftHand:CharacterBody.rightHand;
                for(int f=0;f<5;f++)bodyHand.curl[f]=rig.curl[f];
            }
            float dt=Mathf.Max(Time.deltaTime,.0001f);float speed=(player.position-visualLastPosition).magnitude/dt;
            float turning=Mathf.DeltaAngle(visualLastYaw,player.eulerAngles.y)/dt;
            CharacterBody.Motion(speed,controller.isGrounded,turning,visualLastSpeed>6&&speed<.3f);
            visualLastPosition=player.position;visualLastYaw=player.eulerAngles.y;visualLastSpeed=speed;
        }'''
assert old in s
s=s.replace(old,new)
p.write_text(s,encoding='utf-8')
print('Installed shared skinned hand presentation adapter. Bag physics and movement code unchanged.')
