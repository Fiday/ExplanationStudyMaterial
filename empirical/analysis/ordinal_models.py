"""Cumulative-logit mixed models using SciPy, Gaussian quadrature or Laplace.

P(Y <= k | b) = logistic(threshold[k] - X beta - Z b).
Random intercepts are mutually independent, zero-mean normal. Three categories.
Laplace integrates all participant and incident effects jointly at their mode.
"""
import json, time
from pathlib import Path
import numpy as np
from scipy.special import expit, logsumexp, logit
from scipy.optimize import minimize
from scipy.linalg import cho_factor, cho_solve
from scipy.stats import norm, chi2
from numpy.polynomial.hermite import hermgauss

def log_probs_derivatives(eta, a1, gap, y):
 a2=a1+gap; f1=expit(a1-eta);f2=expit(a2-eta)
 lp=np.where(y==0,-np.logaddexp(0,eta-a1),np.where(y==2,-np.logaddexp(0,a2-eta),-np.logaddexp(0,eta-a2)-np.logaddexp(0,a1-eta)+np.log(-np.expm1(-gap))))
 g=np.where(y==0,f1-1,np.where(y==2,f2,f1+f2-1))
 w=np.where(y==0,f1*(1-f1),np.where(y==2,f2*(1-f2),f1*(1-f1)+f2*(1-f2)))
 return lp,g,w

def central_hessian(fun,x,step=2e-4):
 n=len(x);h=step*np.maximum(1,np.abs(x));out=np.zeros((n,n));f=fun(x)
 for i in range(n):
  ei=np.zeros(n);ei[i]=h[i]
  out[i,i]=(fun(x+ei)-2*f+fun(x-ei))/h[i]**2
  for j in range(i):
   ej=np.zeros(n);ej[j]=h[j]
   out[i,j]=out[j,i]=(fun(x+ei+ej)-fun(x+ei-ej)-fun(x-ei+ej)+fun(x-ei-ej))/(4*h[i]*h[j])
 return out

class OrdinalModel:
 def __init__(self,y,X,terms,groups,method='laplace',nq=30):
  self.y=np.asarray(y,dtype=int)-1;self.X=np.asarray(X,dtype=float);self.terms=list(terms)
  self.method=method;self.nq=nq;self.group_names=list(groups);self.group_codes=[];self.group_counts=[]
  zz=[]
  for name,vals in groups.items():
   levels,code=np.unique(np.asarray(vals).astype(str),return_inverse=True)
   self.group_codes.append(code);self.group_counts.append(len(levels));zz.append(np.eye(len(levels))[code])
  self.Z=np.column_stack(zz) if zz else np.zeros((len(y),0));self.ng=len(groups);self.p=self.X.shape[1]
  if method in ['gh','agq']:
   assert self.ng==1
   x,w=hermgauss(nq);self.nodes=x*np.sqrt(2);self.logweights=np.log(w)-.5*np.log(np.pi)
   self.indices=[np.where(self.group_codes[0]==g)[0] for g in range(self.group_counts[0])]
  self.inner_max_gradient=0.

 def objective(self,t):
  a1=t[0];gap=np.exp(t[1]);beta=t[2:2+self.p];sds=t[2+self.p:];base=self.X@beta
  if self.method=='gh':
   eta=base[:,None]+sds[0]*self.nodes[None,:]
   lp=log_probs_derivatives(eta,a1,gap,self.y[:,None])[0]
   return -sum(logsumexp(lp[ix].sum(axis=0)+self.logweights) for ix in self.indices)
  if self.method=='agq':
   sd=sds[0];total=0.
   for ix in self.indices:
    mu=0.
    for it in range(50):
     lp,g,w=log_probs_derivatives(base[ix]+sd*mu,a1,gap,self.y[ix])
     grad=mu-sd*g.sum();H=1+sd**2*w.sum();step=grad/H
     if abs(grad)<1e-10:break
     rate=1.;old=-lp.sum()+.5*mu**2
     while rate>1e-7:
      candidate=mu-rate*step
      new=-log_probs_derivatives(base[ix]+sd*candidate,a1,gap,self.y[ix])[0].sum()+.5*candidate**2
      if new<=old-1e-4*rate*grad*step:break
      rate*=.5
     mu=candidate
    _,_,w=log_probs_derivatives(base[ix]+sd*mu,a1,gap,self.y[ix]);H=1+sd**2*w.sum()
    us=mu+self.nodes/np.sqrt(H)
    lp=log_probs_derivatives(base[ix,None]+sd*us[None,:],a1,gap,self.y[ix,None])[0].sum(axis=0)
    total+=logsumexp(self.logweights+lp-.5*us**2+.5*self.nodes**2)-.5*np.log(H)
   return -total
  if self.ng==0:return -log_probs_derivatives(base,a1,gap,self.y)[0].sum()
  scale=np.repeat(sds,self.group_counts);Z=self.Z*scale
  q=Z.shape[1];u=np.zeros(q);I=np.eye(q)
  def cond(u):
   return -log_probs_derivatives(base+Z@u,a1,gap,self.y)[0].sum()+.5*(u@u)
  for it in range(60):
   lp,g,w=log_probs_derivatives(base+Z@u,a1,gap,self.y)
   grad=u-Z.T@g;H=I+Z.T@(w[:,None]*Z)
   cf=cho_factor(H,lower=True,check_finite=False);step=cho_solve(cf,grad,check_finite=False)
   if np.max(np.abs(grad))<2e-10:break
   old=-lp.sum()+.5*u@u;rate=1.
   while rate>1e-7 and cond(u-rate*step)>old-1e-4*rate*(grad@step):rate*=.5
   u=u-rate*step
   if np.max(np.abs(rate*step))<1e-11:break
  lp,g,w=log_probs_derivatives(base+Z@u,a1,gap,self.y)
  H=I+Z.T@(w[:,None]*Z)
  cf=cho_factor(H,lower=True,check_finite=False)
  return -lp.sum()+.5*u@u+np.log(np.diag(cf[0])).sum()

 def fit(self,initial=None,multistart=True,compute_hessian=True):
  start_time=time.time();cum=np.cumsum(np.bincount(self.y,minlength=3))[:2]/len(self.y)
  aa=logit(np.clip(cum,.01,.99));base=np.r_[aa[0],np.log(aa[1]-aa[0]),np.zeros(self.p),np.ones(self.ng)]
  starts=[base] if initial is None else [np.array(initial),base]
  if multistart:
   for sd in [.3,2.5]:
    z=base.copy();z[-self.ng:]=sd;starts.append(z)
  bounds=[(-25,25),(-8,6)]+[(-25,25)]*self.p+[(0,20)]*self.ng
  fits=[]
  for x in starts:
   f=minimize(self.objective,x,method='L-BFGS-B',jac='3-point',bounds=bounds,options={'maxiter':1200,'ftol':1e-12,'gtol':1e-6,'maxls':40,'finite_diff_rel_step':1e-5})
   fits.append(f)
  opt=min(fits,key=lambda f:f.fun);self.opt=opt;self.theta=opt.x
  # Near-zero variance dimensions can produce tiny numerical steps and false
  # convergence. Snap only negligible SDs to the boundary and reoptimize the
  # remaining parameters with a larger central-difference step.
  near=[2+self.p+i for i,v in enumerate(opt.x[2+self.p:]) if v<1e-4]
  if near:
   fixed=opt.x.copy();fixed[near]=0.;keep=[i for i in range(len(fixed)) if i not in near]
   def rf(z):
    v=fixed.copy();v[keep]=z;return self.objective(v)
   polished=minimize(rf,fixed[keep],method='L-BFGS-B',jac='3-point',bounds=[bounds[i] for i in keep],options={'maxiter':600,'ftol':1e-13,'gtol':1e-6,'finite_diff_rel_step':1e-4,'maxls':40})
   if polished.fun<=opt.fun+1e-7:
    opt.x=fixed;opt.x[keep]=polished.x;opt.fun=polished.fun;opt.success=polished.success;opt.message=polished.message
   self.theta=opt.x
  t=opt.x;names=['threshold1','log_threshold_gap']+self.terms+['sd_'+n for n in self.group_names]
  boundary=[2+self.p+i for i,s in enumerate(t[2+self.p:]) if s<1e-4]
  active=[i for i in range(len(t)) if i not in boundary]
  cov=np.full((len(t),len(t)),np.nan);ev=[];grad=[]
  if compute_hessian:
   def active_obj(x):
    full=t.copy();full[active]=x;return self.objective(full)
   H=central_hessian(active_obj,t[active]);ev=np.linalg.eigvalsh(H).tolist()
   if min(ev)>0:cov[np.ix_(active,active)]=np.linalg.inv(H)
  self.cov=cov
  for i in active:
   dd=1e-5*max(1,abs(t[i]));a=t.copy();b=t.copy();a[i]+=dd;b[i]-=dd;grad.append((self.objective(a)-self.objective(b))/(2*dd))
  rows=[]
  for j,name in enumerate(self.terms,start=2):
   se=float(np.sqrt(cov[j,j]));est=float(t[j]);z=est/se
   rows.append({'term':name,'beta':est,'se':se,'lower':est-1.96*se,'upper':est+1.96*se,'odds_ratio':float(np.exp(est)),'or_lower':float(np.exp(est-1.96*se)),'or_upper':float(np.exp(est+1.96*se)),'z':z,'p':float(2*norm.sf(abs(z)))})
  out={'method':self.method,'quadrature_points':self.nq if self.method in ['gh','agq'] else None,'n':len(self.y),'group_levels':dict(zip(self.group_names,self.group_counts)),'loglik':float(-opt.fun),'aic':float(2*len(t)+2*opt.fun),'theta':t.tolist(),'parameter_names':names,'covariance':cov.tolist(),'terms':rows,'sd':dict(zip(self.group_names,t[2+self.p:].tolist())),'optimizer_success':bool(opt.success),'optimizer_message':str(opt.message),'max_abs_active_gradient':max(map(abs,grad)) if grad else None,'hessian_min_eigenvalue':min(ev) if ev else None,'boundary_sd_parameters':[names[i] for i in boundary],'multistart_objectives':[float(v.fun) for v in fits],'seconds':time.time()-start_time}
  self.result=out;return out

def design(d,interaction=True,association=False,word_count=False):
 cols=[('session2',d.session.eq(2).astype(float)),('session3',d.session.eq(3).astype(float)),('criticality_high',d.criticality),('traffic_high',d.traffic),('highway',d.highway)]
 if interaction:cols += [('session2_x_criticality',d.session.eq(2)*d.criticality),('session3_x_criticality',d.session.eq(3)*d.criticality)]
 if association:cols += [('frequency_less',d.frequency.eq('Less').astype(float)),('frequency_never',d.frequency.eq('Never').astype(float))]
 if word_count:cols += [('word_count_per10',(d.word_count-d.word_count.mean())/10)]
 return np.column_stack([np.asarray(v) for k,v in cols]),[k for k,v in cols]

def lrt(full,reduced,df):
 value=max(0,2*(full['loglik']-reduced['loglik']));return {'chi2':value,'df':df,'p':float(chi2.sf(value,df))}

