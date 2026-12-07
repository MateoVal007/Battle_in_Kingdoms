using UnityEngine;

namespace Kingdoms.Survival
{
    public sealed class SurvivalProjectile : MonoBehaviour
    {
        public SurvivalArena arena;
        public Vector3 velocity;
        public int owner,damage;
        public bool ice,dagger,fire,bomb;
        public float bombFuse=EnemyBombVisual.Fuse;
        EnemyBombVisual bombVisual;
        float remaining=3;
        bool deflected;
        float deflectAge;
        Vector3 spinVel;

        public static SurvivalProjectile Create(SurvivalArena game,Vector3 position,Vector3 speed,int owner,int damage,bool frozen,bool dagger,bool fire=false,bool bomb=false)
        {
            var go=GameObject.CreatePrimitive(dagger?PrimitiveType.Cube:PrimitiveType.Sphere);
            go.name=bomb?"Bomba del lanzabombas":dagger?"Daga en vuelo":frozen?"Proyectil de hielo":"Proyectil mágico";
            var collider=go.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
            go.transform.position=position;go.transform.localScale=dagger?new Vector3(.08f,.08f,.6f):Vector3.one*.32f;
            go.GetComponent<Renderer>().sharedMaterial=dagger?game.steel:frozen?game.protection:fire?game.amber:game.basicSpell?game.basicSpell:game.amber;
            var bolt=go.AddComponent<SurvivalProjectile>();bolt.arena=game;bolt.owner=owner;bolt.damage=damage;bolt.ice=frozen;bolt.dagger=dagger;bolt.fire=fire;bolt.bomb=bomb;bolt.velocity=speed;
            if(bomb){bolt.bombVisual=go.AddComponent<EnemyBombVisual>();bolt.bombVisual.Present(bolt.bombFuse,true);}
            if(!dagger&&!bomb&&(frozen||fire))VillageSpellVisual.Attach(go,frozen,1,use3D:true);
            else if(!dagger&&!bomb&&owner>=0)VillageSpellVisual.AttachArcane(go,1,use3D:true);
            if(speed.sqrMagnitude>.001f)
            {
                go.transform.rotation=Quaternion.LookRotation(speed.normalized);
                go.GetComponent<VillageSpellVisual>()?.Orient3D(speed);
            }
            game.projectiles.Add(bolt);return bolt;
        }

        void DeflectOffShield(SurvivalHero hero)
        {
            deflected = true;
            deflectAge = 0f;
            Vector3 fwd = hero.heading.sqrMagnitude > 0.01f ? hero.heading.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized * (Random.value > 0.5f ? 1f : -1f);
            velocity = fwd * Random.Range(7.5f, 11.5f) + side * Random.Range(3.5f, 6.5f) + Vector3.up * Random.Range(7.5f, 11f);
            spinVel = new Vector3(Random.Range(420f, 820f), Random.Range(-640f, 640f), Random.Range(-720f, 720f));
            SpawnSpark(transform.position);
        }

        static void SpawnSpark(Vector3 pos)
        {
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "Chispa escudo nivel 2";
            spark.transform.position = pos;
            spark.transform.localScale = Vector3.one * 0.30f;
            var c = spark.GetComponent<Collider>();
            if (c) Destroy(c);
            var r = spark.GetComponent<Renderer>();
            if (r)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                var mat = new Material(shader);
                mat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.52f, 1f));
                mat.color = new Color(1f, 0.92f, 0.52f, 1f);
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Destroy(spark, 0.14f);
        }

        bool IsOffCamera()
        {
            var cam = Camera.main;
            if (!cam) return false;
            var vp = cam.WorldToViewportPoint(transform.position);
            return vp.z < 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f;
        }

        public void Tick(float dt)
        {
            if (deflected)
            {
                velocity += Vector3.down * 25f * dt;
                transform.position += velocity * dt;
                transform.Rotate(spinVel * dt, Space.Self);
                deflectAge += dt;
                if (deflectAge > 0.95f || (deflectAge > 0.18f && IsOffCamera())) Remove();
                return;
            }

            if(bomb)
            {
                float before=bombFuse;
                if(before>0)
                {
                    EnemyBombVisual.Advance(transform,ref velocity,dt);
                    foreach(var hero in arena.heroes)
                    {
                        if(!hero||hero.Down||!hero.CanBlockFrom(transform.position))continue;
                        if(Vector3.Distance(hero.transform.position+Vector3.up*.95f,transform.position)<1.1f)
                        {
                            hero.Damage(damage,transform.position,true,out bool blocked);
                            if(blocked){DeflectOffShield(hero);return;}
                        }
                    }
                }
                bombFuse-=dt;
                if(before>0&&bombFuse<=0)
                {
                    BattleSoundManager.Play(BattleSfx.ExplosionBomb,0.90f);
                    velocity=Vector3.zero;
                    foreach(var hero in arena.heroes)
                        if(!hero.Down&&Vector3.Distance(hero.transform.position+Vector3.up*.7f,transform.position)<EnemyBombVisual.BlastRadius&&arena.ClearLine(transform.position,hero.transform.position+Vector3.up*.7f))
                            hero.Damage(damage,transform.position);
                }
                if(bombFuse< -EnemyBombVisual.BlastDuration)Remove();return;
            }
            var from=transform.position;var step=velocity*dt;
            foreach(var wall in Physics.SphereCastAll(from,.12f,step.normalized,step.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(!wall.collider.GetComponentInParent<SurvivalHero>()&&!wall.collider.GetComponentInParent<SurvivalEnemy>()){GetComponent<VillageSpellVisual>()?.Impact();Remove();return;}
            var to=from+step;
            if(owner>=0)
            {
                foreach(var foe in arena.enemies)
                    if(foe&&foe.health>0&&SegmentDistance(from,to,foe.transform.position+Vector3.up*(foe.Giant?1.8f:1))<(foe.Giant?1.2f:.65f))
                    {foe.Hit(damage,ice,from,true);BattleSoundManager.Play(BattleSfx.HitMagic,0.80f);GetComponent<VillageSpellVisual>()?.Impact();Remove();return;}
            }
            else foreach(var hero in arena.heroes)
                if(!hero.Down&&SegmentDistance(from,to,hero.transform.position+Vector3.up)<.65f)
                {
                    hero.Damage(damage,from,true,out bool blocked);
                    if(blocked){DeflectOffShield(hero);return;}
                    Remove();return;
                }
            transform.position=to;if(velocity.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(velocity);
            remaining-=dt;if(remaining<=0)Remove();
        }
        static float SegmentDistance(Vector3 a,Vector3 b,Vector3 p)
        {var d=b-a;float t=d.sqrMagnitude>.000001f?Mathf.Clamp01(Vector3.Dot(p-a,d)/d.sqrMagnitude):0;return Vector3.Distance(p,a+d*t);}
        void Remove(){arena.projectiles.Remove(this);Destroy(gameObject);}
        void OnDestroy(){if(arena)arena.projectiles.Remove(this);}
        void LateUpdate()
        {
            if(deflected)return;
            if(bomb){if(!bombVisual)bombVisual=gameObject.AddComponent<EnemyBombVisual>();bombVisual.Present(bombFuse,true);return;}
            if(dagger||bomb)return;
            var spell=GetComponent<VillageSpellVisual>();
            if(spell&&velocity.sqrMagnitude>.001f)spell.Orient3D(velocity);
        }
    }
}
