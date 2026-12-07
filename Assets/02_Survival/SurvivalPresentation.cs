using System.Linq;
using UnityEngine;

namespace Kingdoms.Survival
{
    public sealed class SurvivalHeroView : MonoBehaviour
    {
        public SurvivalHero hero;
        GameObject root;
        VillageWarriorVisual warrior;
        VillageMageVisual mage;
        Animator active;
        GameObject bubble;
        string state;
        int serial;
        float impactUntil;
        int previousArmor;
        VillageRastanDeathEffect rastanDeath;
        Renderer[] cachedRenderers;
        MaterialPropertyBlock flashBlock;
        bool wasFlashing;
        bool wasDown;
        bool wasAirborne;
        float jumpStartUntil, landUntil;
        public void Initialize()
        {
            var prefab=Resources.Load<GameObject>(hero.IsMage?"VillageMageVisual":"VillageWarriorVisual");
            if(!prefab)return;
            root=Instantiate(prefab,transform,false);root.transform.localScale=Vector3.one*1.1f;
            warrior=root.GetComponent<VillageWarriorVisual>();if(warrior)warrior.enabled=false;
            mage=root.GetComponent<VillageMageVisual>();if(mage)mage.enabled=false;
            foreach(var old in root.GetComponentsInChildren<SwordSidePreview>(true))old.enabled=false;
            bubble=GameObject.CreatePrimitive(PrimitiveType.Sphere);bubble.name="Protección redonda del mago";bubble.transform.SetParent(transform,false);bubble.transform.localPosition=Vector3.up;bubble.transform.localScale=Vector3.one*2.6f;var c=bubble.GetComponent<Collider>();c.enabled=false;Destroy(c);var br=bubble.GetComponent<Renderer>();br.sharedMaterial=VillageSpellVisual.GetProtectionShieldMaterial(hero.arena.protection);br.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;br.receiveShadows=false;bubble.SetActive(false);
        }
        public void Impact(){impactUntil=Time.time+.36f;}
        void LateUpdate()
        {
            if(!root)return;
            if(warrior&&previousArmor>0&&hero.armor==0&&!hero.equipped&&!hero.Down)warrior.BeginArmorBreak();
            if(hero.guarding&&hero.armor<previousArmor)impactUntil=Time.time+.36f;
            previousArmor=hero.armor;
            root.transform.localRotation=Quaternion.LookRotation(hero.heading.sqrMagnitude>.01f?hero.heading:Vector3.forward);
            Animator next;
            if(!wasAirborne&&hero.airborne)jumpStartUntil=Time.time+.16f;
            if(wasAirborne&&!hero.airborne)landUntil=Time.time+.24f;
            wasAirborne=hero.airborne;
            bool breaking=warrior&&!hero.Down&&!hero.equipped&&warrior.ArmorBreakPlaying;
            bool useAerialSlash=!hero.IsMage&&hero.equipped&&!hero.Down&&hero.airborne&&hero.attackAge<.46f&&warrior&&warrior.equipped&&warrior.equipped.HasState(0,Animator.StringToHash("SwordAerialA"));
            bool jogging=warrior&&hero.equipped&&!hero.Down&&!hero.airborne&&Time.time>=landUntil&&!hero.guarding&&hero.attackAge>=.48f&&hero.moveSpeed>.15f;
            bool library=breaking||jogging||(!hero.IsMage&&hero.equipped&&!hero.Down&&!useAerialSlash&&hero.attackAge<.48f&&warrior.libraryAttack);
            bool punch=warrior&&!hero.equipped&&!hero.Down&&!breaking&&hero.attackAge<warrior.punchDuration&&warrior.libraryBare;
            if(hero.IsMage)next=mage.animator;
            else
            {
                warrior.bare.gameObject.SetActive(!hero.equipped&&!library&&!punch);
                warrior.equipped.gameObject.SetActive(hero.equipped&&!library);
                if(warrior.libraryAttack)warrior.libraryAttack.gameObject.SetActive(library);
                if(warrior.libraryBare)warrior.libraryBare.gameObject.SetActive(punch);
                warrior.SetLibraryGear(!breaking);
                next=library?warrior.libraryAttack:punch?warrior.libraryBare:hero.equipped?warrior.equipped:warrior.bare;
            }
            if(active!=next){active=next;state=null;}
            bool changed=serial!=hero.attackSerial;serial=hero.attackSerial;
            bool moving=hero.moveSpeed>.15f;
            string clip;
            if(hero.IsMage)clip=hero.Down?"Idle":hero.attackAge<.36f?(hero.airborne?"AirCast":"Cast"):hero.airborne?"Jump":moving?"Walk":"Idle";
            else if(breaking)clip="ShieldBreak";
            else if(jogging)clip="JogEquipped";
            else if(useAerialSlash)clip="SwordAerialA";
            else if(library)clip="SwordAttack";
            else if(punch)clip="PunchJab";
            else if(hero.Down)clip=hero.equipped?"ReadyEquipped":"Ready";
            else if(hero.airborne&&hero.attackAge>=.3f)
            {
                string js=hero.equipped?"JumpStartEquipped":"JumpStart";
                clip=(Time.time<jumpStartUntil&&active&&active.HasState(0,Animator.StringToHash(js)))?js:(hero.equipped?"JumpEquipped":"Jump");
            }
            else if(Time.time<landUntil)clip=hero.equipped?"LandEquipped":"Land";
            else if(hero.attackAge<.3f)clip=hero.equipped?"SwordSlash":"Punch";
            else if(hero.guarding)clip=Time.time<impactUntil?"BlockImpact":"Guard";
            else clip=moving?(hero.equipped?"RunEquipped":"Run"):(hero.equipped?"ReadyEquipped":"Ready");
            // Restore Rastan death bones & materials BEFORE evaluating Animator on revive!
            if(!rastanDeath)
            {
                rastanDeath=root.GetComponent<VillageRastanDeathEffect>();
                if(!rastanDeath)rastanDeath=root.AddComponent<VillageRastanDeathEffect>();
            }
            var deathVariant=hero.IsMage?VillageRastanDeathEffect.Variant.Mage
                :(hero.equipped?VillageRastanDeathEffect.Variant.ArmoredWarrior:VillageRastanDeathEffect.Variant.BareWarrior);
            bool revived=wasDown&&!hero.Down;
            if(!hero.Down)rastanDeath.SyncState(false,active?active.transform:root.transform,deathVariant);
            if(revived)state=null;
            wasDown=hero.Down;

            if(active)
            {
                active.speed=hero.Down?0f:1f;
                if(state!=clip||(changed&&hero.attackAge<.5f))
                {if(state==null)active.Play(clip,0,0);else active.CrossFadeInFixedTime(clip,.08f,0,0);active.Update(0);state=clip;}
            }
            if(library&&active&&active.isHuman)warrior.AlignLibraryPose(hero.heading,jogging);
            else if(punch&&active&&active.isHuman)SwordSidePreview.AlignAttack(active,hero.heading);
            bubble.SetActive(hero.IsMage&&hero.protectedByMagic&&!hero.Down);

            if(hero.Down)
                rastanDeath.SyncState(true,active?active.transform:root.transform,deathVariant);

            bool reviving=rastanDeath&&rastanDeath.IsReviving;
            bool flash=!hero.Down&&!reviving&&Time.time<hero.immuneUntil&&Mathf.FloorToInt(Time.time*10)%2==0;
            if(cachedRenderers==null)cachedRenderers=root.GetComponentsInChildren<Renderer>(true);
            if(flash)
            {
                if(flashBlock==null)flashBlock=new MaterialPropertyBlock();
                flashBlock.SetColor("_BaseColor",new Color(1,.55f,.5f));
                foreach(var r in cachedRenderers)if(r)r.SetPropertyBlock(flashBlock);
            }
            else if(wasFlashing&&!hero.Down)
                foreach(var r in cachedRenderers)if(r)r.SetPropertyBlock(null);
            wasFlashing=flash;
        }
    }

    public sealed class SurvivalEnemyView : MonoBehaviour
    {
        public SurvivalEnemy enemy;
        GameObject model,shield;
        Animator animator;
        ArcadeFireBurnDeath fireBurn;
        bool fireBurnStarted;
        string state;
        int attack,health,resistance,finalStagger;
        float heldUntil,hitFlashUntil,nextHitAnimAt;
        bool usingGiantRig,wasHitFlashing;
        Renderer[] cachedRenderers;
        MaterialPropertyBlock hitFlashBlock;
        Transform mace;
        LineRenderer danger;
        FrozenEnemyVisual freezeVisual;
        Vector3 previousPosition;
        public void Initialize()
        {
            GameObject prefab = null;
            if (enemy.Giant)
            {
                prefab = Resources.Load<GameObject>("VillageGiantVisual");
                usingGiantRig = prefab != null;
            }
            if (!prefab)
                prefab = Resources.Load<GameObject>(enemy.Bomber?(enemy.id%2==1?"VillageBomber1Visual":"VillageBomberVisual"):enemy.kind==FoeKind.Goblin?"VillageGoblinVisual":enemy.kind==FoeKind.Dagger?"VillageDaggerVisual":"VillageEnemy1Visual");
            model=Instantiate(prefab,transform,false);
            var dagger=model.GetComponent<VillageDaggerVisual>();
            if(dagger){animator=dagger.animator;shield=dagger.shield;dagger.enabled=false;model.transform.localRotation=Quaternion.Euler(0,180,0);}
            else {var normal=model.GetComponent<VillageEnemyVisual>();animator=normal.animator;normal.enabled=false;}
            // GiantEnemy_Animado is 3.20m native -> 1.50x = 4.80m towering boss (more than 2.3x hero height)!
            float scale = enemy.Giant ? (usingGiantRig ? 1.50f : 1.95f) : (enemy.kind==FoeKind.Goblin ? 1f : 1.05f);
            model.transform.localScale=Vector3.one*scale;
            health=enemy.health;resistance=enemy.shieldHealth;finalStagger=enemy.finalStaggerSerial;previousPosition=transform.position;
            cachedRenderers=model.GetComponentsInChildren<Renderer>(true);
            if(enemy.Giant && !usingGiantRig)
            {
                var pivot=new GameObject("Maza · pivote");pivot.transform.SetParent(transform,false);pivot.transform.localPosition=new Vector3(.65f,2.4f,.25f);mace=pivot.transform;
                Piece("Mango",PrimitiveType.Cylinder,new Vector3(0,-.65f,0),new Vector3(.14f,.85f,.14f),enemy.arena.stone,mace);
                Piece("Cabeza de maza",PrimitiveType.Sphere,new Vector3(0,-1.4f,0),Vector3.one*.85f,enemy.arena.steel,mace);
                for(int i=0;i<6;i++){float angle=i*Mathf.PI/3;Piece("Punta de maza",PrimitiveType.Cube,new Vector3(Mathf.Cos(angle)*.4f,-1.4f,Mathf.Sin(angle)*.4f),Vector3.one*.22f,enemy.arena.steel,mace);}
            }
            var warning=new GameObject("Aviso del ataque");warning.transform.SetParent(transform,false);danger=warning.AddComponent<LineRenderer>();danger.loop=true;danger.positionCount=64;danger.widthMultiplier=enemy.Giant?.16f:.06f;danger.sharedMaterial=enemy.arena.warning;
            freezeVisual=gameObject.AddComponent<FrozenEnemyVisual>();
        }
        static void Piece(string name,PrimitiveType type,Vector3 p,Vector3 s,Material mat,Transform parent)
        {var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=s;go.GetComponent<Renderer>().sharedMaterial=mat;var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);}
        void LateUpdate()
        {
            if(!animator)return;
            freezeVisual.Present(enemy.IsFrozen);
            var movement=transform.position-previousPosition;previousPosition=transform.position;
            if(enemy.IsFrozen){danger.enabled=false;health=enemy.health;resistance=enemy.shieldHealth;attack=enemy.attackSerial;finalStagger=enemy.finalStaggerSerial;return;}
            transform.rotation=Quaternion.LookRotation(enemy.heading.sqrMagnitude>.01f?enemy.heading:Vector3.back);
            if(shield)shield.SetActive(enemy.shieldHealth>0);
            string next=null;
            bool restart=false;
            float animSpeed=1f;
            bool tookDamage = enemy.health < health;
            if (tookDamage && enemy.health > 0)
                hitFlashUntil = Time.time + 0.14f;

            if(enemy.health<=0)
            {
                next="Fall";
                if(!fireBurnStarted)
                {
                    fireBurnStarted=true;
                    if(!fireBurn) fireBurn=gameObject.AddComponent<ArcadeFireBurnDeath>();
                    fireBurn.Begin(model ? model : gameObject, 1.32f);
                }
            }
            else if(fireBurnStarted)
            {
                fireBurnStarted=false;
                fireBurn?.Restore();
            }
            if(enemy.health<=0) { }
            else if(enemy.shieldHealth<resistance&&enemy.shieldHealth>0){next="ShieldImpact";restart=true;heldUntil=Time.time+.37f;}
            else if(attack!=enemy.attackSerial)
            {
                next=enemy.kind==FoeKind.Dagger?"Throw":"Attack";
                restart=true;
                float windup=Mathf.Max(.15f,enemy.windupRemaining);
                // GiantAttack is 48f @ 24fps (2.0s) with F18 impact at 0.75s -> exact sync with Strike()!
                animSpeed=enemy.kind==FoeKind.Dagger?1f:(enemy.Giant&&usingGiantRig ? (.75f/windup) : (.433333f/windup));
                heldUntil=Time.time+(enemy.Giant&&usingGiantRig ? (2.00f/animSpeed)*.92f : enemy.Giant ? 1.35f : Mathf.Max(.72f,1.25f/animSpeed));
            }
            else if(enemy.Giant)
            {
                // Giant super-armor: NEVER interrupt an active attack or stagger on regular blows;
                // ONLY stagger with "Hit" on final blows (finalStaggerSerial) while NOT mid-swing!
                bool midAttack = enemy.preparing || (state == "Attack" && Time.time < heldUntil);
                bool finalBlow = enemy.finalStaggerSerial != finalStagger
                    || (tookDamage && enemy.health > 0 && enemy.health <= enemy.maxHealth * 0.25f && Time.time >= heldUntil + 0.25f);
                if (!midAttack && finalBlow)
                {
                    next = "Hit";
                    restart = true;
                    heldUntil = Time.time + 0.45f;
                }
                else if (Time.time >= heldUntil)
                {
                    next = enemy.moveSpeed > .1f ? "Walk" : "Idle";
                }
            }
            else if(tookDamage && Time.time >= nextHitAnimAt){next="Hit";restart=true;heldUntil=Time.time+.38f;nextHitAnimAt=Time.time+2.6f;}
            else if(Time.time>=heldUntil)next=enemy.moveSpeed>.1f?enemy.Bomber&&Vector3.Dot(movement,enemy.heading)<0?"WalkBack":"Walk":"Idle";
            health=enemy.health;resistance=enemy.shieldHealth;attack=enemy.attackSerial;finalStagger=enemy.finalStaggerSerial;
            if(next!=null&&(next!=state||restart))
            {
                animator.speed=animSpeed;
                if(state==null||next=="Fall"||restart)animator.Play(next,0,0);
                else animator.CrossFadeInFixedTime(next,.065f,0,0);
                state=next;
            }
            // Brief visual armor/flesh flash when an enemy takes a hit without staggering!
            if (cachedRenderers != null)
            {
                bool flashing = enemy.health > 0 && Time.time < hitFlashUntil;
                if (flashing)
                {
                    if (hitFlashBlock == null) hitFlashBlock = new MaterialPropertyBlock();
                    hitFlashBlock.SetColor("_BaseColor", new Color(1.25f, 0.78f, 0.68f, 1f));
                    foreach (var r in cachedRenderers) if (r) r.SetPropertyBlock(hitFlashBlock);
                }
                else if (wasHitFlashing)
                {
                    foreach (var r in cachedRenderers) if (r) r.SetPropertyBlock(null);
                }
                wasHitFlashing = flashing;
            }
            danger.enabled=enemy.preparing&&enemy.health>0;
            if(danger.enabled)
            {
                var center=transform.position+enemy.heading*(enemy.Giant?2.65f:1);
                float radius=enemy.Giant?3.9f:1.4f;
                for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64;danger.SetPosition(i,center+new Vector3(Mathf.Cos(a)*radius,.06f,Mathf.Sin(a)*radius));}
            }
            if(mace)mace.localRotation=Quaternion.Euler(enemy.preparing?-Mathf.Lerp(30,120,1-enemy.windupRemaining/1.2f):20,0,-20);
        }
    }
}
