import {randomUUID} from 'node:crypto';
// Local in-memory test only. Never run against production.
import assert from 'node:assert/strict';
const base = process.env.BASE || 'http://127.0.0.1:5240';
if (!['localhost','127.0.0.1','::1'].includes(new URL(base).hostname)) throw new Error('local-only test');
async function call(method,path,body,token){if(path==="/api/v1/checkout" && body && !body.requestId) body={...body,requestId:randomUUID()}; const r=await fetch(base+path,{method,headers:{...(body===undefined?{}:{'content-type':'application/json'}),...(token?{authorization:`Bearer ${token}`}:{})},body:body===undefined?undefined:JSON.stringify(body)}); const text=await r.text(); let data; try{data=JSON.parse(text)}catch{data=text} return {status:r.status,data}; }
function expect(r,status,label){assert.equal(r.status,status,`${label}: ${JSON.stringify(r.data)}`);return r.data;}
const admin=expect(await call('POST','/api/v1/auth/login',{identifier:'admin@northwindsoft.example',password:'Password123!'}),200,'admin').token;
const categories=expect(await call('GET','/api/v1/categories'),200,'categories');
const category=categories.find(x=>x.productCount>=2), p=category.pricing;
expect(await call('PUT',`/api/v1/categories/${category.id}`,{...category,...p,usersIncluded:30,maxUsers:50,pricePerUserToman:100000},admin),200,'category change');
const products=expect(await call('GET','/api/v1/products?pageSize=100'),200,'products').items.filter(x=>x.categorySlug===category.slug).slice(0,2);
assert.equal(products.length,2);
const n=Date.now().toString(), email=`category-${n}@example.com`, sessionKey=`category-${n}`;
expect(await call('POST','/api/v1/admin/customers',{fullName:'خریدار تست',email,password:'Password123!',phone:'09121234567'},admin),201,'customer');
const user=expect(await call('POST','/api/v1/auth/login',{identifier:email,password:'Password123!'}),200,'login').token;
for(const product of products) expect(await call('POST','/api/v1/cart/items',{sessionKey,productId:product.id,users:35},user),200,'add item');
let cart=expect(await call('GET',`/api/v1/cart?sessionKey=${sessionKey}`,undefined,user),200,'cart');
assert.equal(cart.items.length,2);assert.equal(cart.categoryCapacities.length,1);assert.equal(cart.categoryCapacities[0].amountToman,500000);assert.equal(cart.categoryCapacities[0].resultingCapacity,35);
assert.equal(cart.subtotalToman,cart.items.reduce((a,i)=>a+i.lineBaseTotalToman,0)+500000);
const first=cart.items[0], second=cart.items[1];
cart=expect(await call('PUT',`/api/v1/cart/items/${first.id}/configuration?sessionKey=${sessionKey}`,{users:36},user),200,'sync users');
assert.ok(cart.items.every(i=>i.users===36));assert.equal(cart.categoryCapacities[0].amountToman,600000);
cart=expect(await call('PUT',`/api/v1/cart/items/${second.id}/configuration?sessionKey=${sessionKey}`,{users:35},user),200,'lower users');
assert.ok(cart.items.every(i=>i.users===35));assert.equal(cart.categoryCapacities[0].amountToman,500000);
cart=expect(await call('PUT',`/api/v1/cart/items/${first.id}?sessionKey=${sessionKey}`,{quantity:2},user),200,'quantity');
assert.equal(cart.categoryCapacities[0].amountToman,500000);
cart=expect(await call('PUT',`/api/v1/cart/items/${first.id}?sessionKey=${sessionKey}`,{quantity:1},user),200,'quantity reset');
let input={sessionKey,billingName:'خریدار تست',billingEmail:email,billingMobile:'09121234567',expectedTotalToman:cart.totalToman};
let stale=await call('POST','/api/v1/checkout',{...input,expectedTotalToman:cart.totalToman+1},user);assert.equal(stale.status,422);assert.equal(stale.data.code,'cart_total_changed');
const result=expect(await call('POST','/api/v1/checkout',input,user),201,'checkout');assert.equal(result.order.totalToman,cart.totalToman);assert.equal(result.order.categoryCapacities[0].amountToman,500000);
expect(await call('POST','/api/v1/cart/items',{sessionKey,productId:products[0].id,users:35},user),200,'later add');
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${sessionKey}`,undefined,user),200,'later cart');assert.equal(cart.categoryCapacities[0].amountToman,0);assert.equal(cart.categoryCapacities[0].resultingCapacity,35);
const invoice=expect(await call('GET',`/api/v1/invoices/${result.order.invoice.id}`,undefined,user),200,'invoice');assert.equal(invoice.order.categoryCapacities[0].amountToman,500000);
let staff=expect(await call('GET','/api/v1/admin/category-capacities',undefined,admin),200,'staff review');assert.ok(staff.some(x=>x.email===email && x.seats===35 && x.activationPending));
let denied=await call('GET','/api/v1/admin/category-capacities',undefined,user);assert.equal(denied.status,403);
expect(await call('PATCH',`/api/v1/admin/orders/${result.order.id}/status`,{status:'Refunded'},admin),200,'refund');
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${sessionKey}`,undefined,user),200,'review cart');assert.equal(cart.categoryCapacities[0].requiresReview,true);
const blocked=await call('POST','/api/v1/checkout',{...input,expectedTotalToman:cart.totalToman},user);assert.equal(blocked.status,422);assert.equal(blocked.data.code,'category_capacity_review_required');
const customerId=expect(await call('GET','/api/v1/account/me',undefined,user),200,'profile').id;
expect(await call('PUT',`/api/v1/admin/category-capacities/${customerId}/${category.id}`,{seats:30,activationPending:true},admin),204,'manual review');
cart=expect(await call('GET',`/api/v1/cart?sessionKey=${sessionKey}`,undefined,user),200,'reviewed cart');assert.equal(cart.categoryCapacities[0].requiresReview,false);assert.equal(cart.categoryCapacities[0].amountToman,500000);

console.log('PASS local API: shared category charge, price-change rejection, checkout, later order, invoice snapshot, manual activation and authorization');
