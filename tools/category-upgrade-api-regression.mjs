import {randomUUID} from 'node:crypto';
// Destructive only to local in-memory demo; never run against a real host.
import assert from 'node:assert/strict';
const base=process.env.BASE || 'http://127.0.0.1:5241';
if (!['localhost','127.0.0.1','::1'].includes(new URL(base).hostname)) throw Error('local only');
async function call(method,path,body,token){if(path==="/api/v1/checkout" && body && !body.requestId) body={...body,requestId:randomUUID()};const r=await fetch(base+path,{method,headers:{...(body===undefined?{}:{'content-type':'application/json'}),...(token?{authorization:`Bearer ${token}`}:{})},body:body===undefined?undefined:JSON.stringify(body)});const t=await r.text();let data;try{data=JSON.parse(t)}catch{data=t}return {status:r.status,data};}
function expect(r,status,where){assert.equal(r.status,status,`${where}: ${JSON.stringify(r.data)}`);return r.data;}
const admin=expect(await call('POST','/api/v1/auth/login',{identifier:'admin@northwindsoft.example',password:'Password123!'}),200,'admin').token;
const category=(await call('GET','/api/v1/categories')).data.find(x=>x.productCount>=2);
expect(await call('PUT',`/api/v1/categories/${category.id}`,{...category,...category.pricing,usersIncluded:30,maxUsers:50,pricePerUserToman:100000},admin),200,'set category');
const products=(await call('GET','/api/v1/products?pageSize=100')).data.items.filter(x=>x.categorySlug===category.slug).slice(0,2);const n=Date.now().toString();
async function makeUser(suffix){const email=`upgrade-${suffix}-${n}@example.com`;expect(await call('POST','/api/v1/admin/customers',{fullName:'خریدار تست',email,password:'Password123!',phone:'09121234567'},admin),201,'create');return {email,token:expect(await call('POST','/api/v1/auth/login',{identifier:email,password:'Password123!'}),200,'login').token};}
const user=await makeUser('a'), other=await makeUser('b'), key=`upgrade-${n}`;
const upgradePath=`/api/v1/cart/category-upgrades/${category.id}?sessionKey=${key}`;
assert.equal((await call('PUT',upgradePath,{requestedUsers:35})).status,401,'guest rejected');
let r=await call('PUT',upgradePath,{requestedUsers:35},other.token);assert.equal(r.status,422);assert.equal(r.data.code,'category_capacity_not_owned');
expect(await call('POST','/api/v1/cart/items',{sessionKey:key,productId:products[0].id,users:30},user.token),200,'base product');
let cart=expect(await call('GET',`/api/v1/cart?sessionKey=${key}`,undefined,user.token),200,'base cart');
const input={sessionKey:key,billingName:'مریم تست',billingEmail:user.email,billingMobile:'09123456789',expectedTotalToman:cart.totalToman};
expect(await call('POST','/api/v1/checkout',input,user.token),201,'base checkout');
let mine=expect(await call('GET','/api/v1/account/category-capacities',undefined,user.token),200,'owned categories');assert.equal(mine.find(x=>x.categoryId===category.id).seats,30);
assert.equal((await call('PUT',upgradePath,{requestedUsers:30},user.token)).status,400,'no-op rejected');
assert.equal((await call('PUT',upgradePath,{requestedUsers:51},user.token)).status,400,'over max rejected');
cart=expect(await call('PUT',upgradePath,{requestedUsers:36},user.token),200,'upgrade');
cart=expect(await call('PUT',upgradePath,{requestedUsers:35},user.token),200,'replace upgrade');
assert.equal(cart.items.length,0);assert.equal(cart.itemCount,1);assert.equal(cart.capacityUpgrades.length,1);assert.equal(cart.categoryCapacities[0].amountToman,500000);assert.equal(cart.subtotalToman,500000);assert.equal(cart.installationFeeToman,0);
let stale=await call('POST','/api/v1/checkout',{...input,expectedTotalToman:cart.totalToman+1},user.token);assert.equal(stale.status,422);assert.equal(stale.data.code,'cart_total_changed');
let result=expect(await call('POST','/api/v1/checkout',{...input,expectedTotalToman:cart.totalToman},user.token),201,'upgrade checkout');
assert.equal(result.order.items.length,0,'no product purchased');assert.equal(result.order.categoryCapacities[0].additionalUsers,5);assert.equal(result.order.categoryCapacities[0].amountToman,500000);assert.equal(result.order.totalToman,cart.totalToman);
let invoice=expect(await call('GET',`/api/v1/invoices/${result.order.invoice.id}`,undefined,user.token),200,'upgrade invoice');assert.equal(invoice.order.categoryCapacities[0].amountToman,500000);
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${key}`,undefined,user.token),200,'cart cleared');assert.equal(cart.itemCount,0);assert.equal(cart.capacityUpgrades.length,0);
mine=expect(await call('GET','/api/v1/account/category-capacities',undefined,user.token),200,'updated capacity');assert.equal(mine.find(x=>x.categoryId===category.id).seats,35);assert.equal(mine.find(x=>x.categoryId===category.id).activationPending,true);
assert.equal((await call('PUT',upgradePath,{requestedUsers:35},user.token)).status,400,'already purchased rejected');
cart=expect(await call('PUT',upgradePath,{requestedUsers:38},user.token),200,'incremental upgrade');assert.equal(cart.categoryCapacities[0].amountToman,300000);
cart=expect(await call('POST','/api/v1/cart/items',{sessionKey:key,productId:products[1].id,users:37},user.token),200,'mixed product');assert.equal(cart.categoryCapacities.length,1);assert.equal(cart.categoryCapacities[0].amountToman,300000);
assert.equal((await call('DELETE',upgradePath,undefined,other.token)).status,404,'cannot delete other cart');
const profile=expect(await call('GET','/api/v1/account/me',undefined,user.token),200,'profile');
expect(await call('PUT',`/api/v1/admin/category-capacities/${profile.id}/${category.id}`,{seats:38,activationPending:true},admin),204,'capacity changed externally');
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${key}`,undefined,user.token),200,'stale cart');assert.equal(cart.capacityUpgrades[0].requiresReconfiguration,true);
const denied=await call('POST','/api/v1/checkout',{...input,expectedTotalToman:cart.totalToman},user.token);assert.equal(denied.status,422);assert.equal(denied.data.code,'category_upgrade_reconfigure_required');
cart=expect(await call('DELETE',upgradePath,undefined,user.token),200,'remove stale upgrade');assert.equal(cart.categoryCapacities[0].amountToman,0);assert.equal(cart.items.length,1);
expect(await call('PUT',upgradePath,{requestedUsers:40},user.token),200,'add new upgrade before refund');
expect(await call('PATCH',`/api/v1/admin/orders/${result.order.id}/status`,{status:'Refunded'},admin),200,'refund standalone');
mine=expect(await call('GET','/api/v1/account/category-capacities',undefined,user.token),200,'refund review');assert.equal(mine.find(x=>x.categoryId===category.id).requiresReview,true);
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${key}`,undefined,user.token),200,'refund cart');assert.equal(cart.capacityUpgrades[0].requiresReconfiguration,true);
const rejected=await call('PUT',upgradePath,{requestedUsers:41},user.token);assert.equal(rejected.status,422);assert.equal(rejected.data.code,'category_capacity_review_required');
console.log('PASS independent upgrade: authorization, bounds, replacement, price, standalone checkout, invoice, mixed cart and refund review');
