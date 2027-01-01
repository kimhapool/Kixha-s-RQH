using u64=unsigned long long;
using i64=long long;
extern "C" {
extern char gc_anchor[];
void* gc_string(const char*);
void* gc_parse(void*,void*);
void gc_init_items(void*,void*);
void* gc_get_item(void*,void*);
void gc_class_init(void*);
void gc_metadata(void*);
void gc_barrier(void*,void*);
void gc_on_init(void*);
void gc_crystal(i64,void*);
void gc_gold(i64,void*);
void gc_boxes(i64,void*);
void gc_auto(i64,void*);
void gc_horn(void*);
void gc_slot(void*);
void gc_speed(float,float,void*);
void gc_tmp(void*,void*,void*);
void gc_log(void*,void*);
void gc_save(void*);
void* gc_notice(void*,void*);
void gc_hide(void*,void*);
void* gc_json(void*,void*);
void gc_box_price(void*,void*);
int gc_box_count(void*);
void gc_box_set(int,void*);
bool gc_has_room(void*);
bool gc_rune_room(void*);
void* gc_generate(int,void*);
void* gc_rune_generate(int,float,void*);
void gc_add_item(void*,void*);
void gc_add_rune(void*,void*);
int gc_random(int,int,void*);
void* gc_show(void*);
void* gc_find(void*);
void* gc_got(void*,void*,bool,void*);
void gc_inventory_ui(void*,void*);
int gc_expansion_level(void*);
void gc_expansion_set(int,void*);
}
template<typename T> T& field(void* p,unsigned n){return *reinterpret_cast<T*>(static_cast<char*>(p)+n);}
static void* metadata(u64 offset){
 auto base=reinterpret_cast<u64>(gc_anchor)-GC_BASE;
 auto slot=*reinterpret_cast<void**>(base+offset);
 gc_metadata(slot);return *static_cast<void**>(slot);
}
static void* flags(){
 auto base=reinterpret_cast<u64>(gc_anchor)-GC_BASE;
 auto slot=*reinterpret_cast<void**>(base+0x36eaad0);
 gc_metadata(slot);
 auto klass=*static_cast<void**>(slot);
 gc_class_init(klass);
 return field<void*>(klass,0xb8);
}
static bool equals(void* str,const char* s){
 if(!str)return false;
 auto n=field<int>(str,0x10);auto chars=reinterpret_cast<unsigned short*>(static_cast<char*>(str)+0x14);
 int i=0;while(s[i]&&i<n){if(chars[i]!=static_cast<unsigned char>(s[i]))return false;++i;}
 return i==n&&!s[i];
}
#include "catalog.h"
struct Task {void* source; u64 remainder;};
extern "C" Task offline_store(void*){
 auto f=flags();field<bool>(f,0x60)=true;field<bool>(f,0x61)=false;field<int>(f,0x64)=0;field<bool>(f,0x70)=true;
 return {nullptr,0};
}
extern "C" void offline_init(void*){
 auto f=flags();if(field<bool>(f,0x70))return;
 field<bool>(f,0x61)=false;
 auto json=gc_parse(gc_string(catalog_json),nullptr);
 if(!json)return;
 gc_init_items(json,nullptr);
 gc_box_price(gc_json(gc_string("{\"s\":1,\"l\":5,\"e\":10,\"r\":5}"),nullptr),nullptr);
 auto free=gc_string("FREE");
 for(auto id:catalog_ids){
  auto item=gc_get_item(gc_string(id),nullptr);
  if(item){field<void*>(item,0x20)=free;gc_barrier(static_cast<char*>(item)+0x20,free);}
 }
 offline_store(nullptr);gc_on_init(nullptr);gc_log(gc_string("GrowCastle offline catalog ready"),nullptr);
}
static bool redeem(void* id){
 offline_init(nullptr);
 auto item=gc_get_item(id,nullptr);if(!item)return false;
 auto list=field<void*>(item,0x40);if(!list)return false;
 auto count=field<int>(list,0x18);auto array=field<void*>(list,0x10);
 if(!array||count<1||count>8)return false;
 // Reject unknown reward kinds before applying a bundle.
 for(int i=0;i<count;i++){
  auto pair=field<void*>(array,0x20+i*8);if(!pair)return false;
  auto name=field<void*>(pair,0x10);double value=field<double>(pair,0x18);
  if(!(value>=0&&value<=1000000))return false;
  if(!(equals(name,"Gold")||equals(name,"Crystal")||equals(name,"ItemBox")||equals(name,"AutoBattle")||equals(name,"GameSpeed")||equals(name,"GoldenHorn")||equals(name,"UnitSlot")))return false;
 }
 for(int i=0;i<count;i++){
  auto pair=field<void*>(array,0x20+i*8);auto name=field<void*>(pair,0x10);double value=field<double>(pair,0x18);i64 amount=static_cast<i64>(value);
  if(equals(name,"Gold"))gc_gold(amount,nullptr);
  else if(equals(name,"Crystal"))gc_crystal(amount,nullptr);
  else if(equals(name,"ItemBox"))gc_boxes(amount,nullptr);
  else if(equals(name,"AutoBattle"))gc_auto(amount,nullptr);
  else if(equals(name,"GameSpeed"))gc_speed(3.0f,static_cast<float>(value)*86400.0f,nullptr);
  else if(equals(name,"GoldenHorn"))gc_horn(nullptr);
  else if(equals(name,"UnitSlot"))gc_slot(nullptr);
 }
 gc_save(nullptr);
 gc_notice(gc_string("FREE - Items received"),nullptr);
 return true;
}
extern "C" void offline_buy(void*,void* row,void*){if(row)redeem(field<void*>(row,0x30));}
extern "C" void offline_extra_buy(void* self,void*){
 if(!self)return;auto klass=field<void*>(self,0);
 auto fn=field<void*>(klass,0x138+11*16);auto method=field<void*>(klass,0x138+11*16+8);
 if(redeem(reinterpret_cast<void*(*)(void*,void*)>(fn)(self,method)))gc_hide(self,nullptr);
}
extern "C" void offline_price(void* self,void*,void*){
 if(self){auto label=field<void*>(self,0x20);if(label)gc_tmp(label,gc_string("FREE"),nullptr);}
}
extern "C" void offline_open_box(void* self,int grade,void*){
 if(!self)return;
 int price=grade==3?1:grade==4?5:grade==5?10:grade==9?5:0;
 if(!price)return;
 int available=gc_box_count(nullptr);
 if(available<price){gc_notice(gc_string("Not enough boxes - get FREE boxes in the shop"),nullptr);return;}
 bool rune=grade==9;
 if(!(rune?gc_rune_room(nullptr):gc_has_room(nullptr))){gc_notice(gc_string("Inventory full"),nullptr);return;}
 void* item=rune?gc_rune_generate(gc_random(8201,8210,nullptr),1.0f,nullptr):gc_generate(grade,nullptr);
 if(!item){gc_notice(gc_string("Could not create item"),nullptr);return;}
 if(rune)gc_add_rune(item,nullptr);else gc_add_item(item,nullptr);
 gc_box_set(available-price,nullptr);
 gc_save(nullptr);
 auto inventory=gc_find(metadata(0x36ea8f8));
 if(inventory)gc_inventory_ui(inventory,nullptr);
 gc_hide(self,nullptr);
 auto window=gc_show(metadata(0x36ea988));
 if(window)gc_got(window,item,false,nullptr);
}
extern "C" void offline_box_odds(void*,void*,void*){
 gc_notice(gc_string("OFFLINE: S/L/E = selected grade. Rune = 9 basic skill runes, equal chance, +1."),nullptr);
}
extern "C" Task offline_expand(void*){
 int level=gc_expansion_level(nullptr),count=gc_box_count(nullptr);
 if(level<4&&count>=25){gc_expansion_set(level+1,nullptr);gc_box_set(count-25,nullptr);gc_save(nullptr);}
 return {nullptr,0};
}

// GameMapWave.OnVictory has finished changing the wave and rewards here.
// Schedule the game's existing local save before returning to its epilogue.
asm(".section .text.offline_victory,\"ax\"\n"
    ".global offline_victory\n"
    "offline_victory:\n"
    "mov x0, xzr\n"
    "bl gc_save\n"
    "ldp x20, x19, [sp, #0x180]\n"
    "b gc_victory_resume\n");
