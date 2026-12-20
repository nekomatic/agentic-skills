// Minimal original sketch: three-state union-find TyVar with Remy levels,
// non-panicking opportunistic path compression, synonym-expanded occurs check,
// and deterministic Meta ID ordering.

use std::cell::RefCell;
use std::rc::Rc;

#[derive(Clone, Debug)]
enum Ty {
    Var(Rc<RefCell<TyVar>>),
    Con(String, Vec<Ty>),
    Syn(String, Vec<Ty>),
}

#[derive(Clone, Debug)]
enum TyVar {
    Unbound { id: u32, level: u32 },
    Link(Ty),
    Generic { id: u32 },
}

fn expand_syn(ty: &Ty, resolve: &dyn Fn(&str, &[Ty]) -> Option<Ty>) -> Ty {
    match ty {
        Ty::Syn(name, args) => match resolve(name, args) {
            Some(expanded) => expand_syn(&expanded, resolve),
            None => ty.clone(),
        },
        _ => ty.clone(),
    }
}

fn try_compress(cell: &RefCell<TyVar>, target: Ty) {
    if let Ok(mut slot) = cell.try_borrow_mut() {
        *slot = TyVar::Link(target);
    }
}

fn follow(ty: &Ty) -> Ty {
    if let Ty::Var(cell) = ty {
        let next = match &*cell.borrow() {
            TyVar::Link(inner) => Some(inner.clone()),
            _ => None,
        };
        if let Some(inner) = next {
            let root = follow(&inner);
            try_compress(cell, root.clone());
            return root;
        }
    }
    ty.clone()
}

fn occurs_and_adjust_level(
    target_id: u32,
    target_level: u32,
    ty: &Ty,
    resolve: &dyn Fn(&str, &[Ty]) -> Option<Ty>,
) -> Result<(), &'static str> {
    let expanded = expand_syn(&follow(ty), resolve);
    match expanded {
        Ty::Var(cell) => {
            let mut slot = cell.borrow_mut();
            if let TyVar::Unbound { id, level } = &mut *slot {
                if *id == target_id {
                    return Err("InfiniteType");
                }
                if *level > target_level {
                    *level = target_level;
                }
            }
            Ok(())
        }
        Ty::Con(_, args) | Ty::Syn(_, args) => {
            for arg in &args {
                occurs_and_adjust_level(target_id, target_level, arg, resolve)?;
            }
            Ok(())
        }
    }
}

fn generalise(ty: &Ty, current_level: u32) -> Ty {
    let root = follow(ty);
    match root {
        Ty::Var(cell) => {
            let mut slot = cell.borrow_mut();
            if let TyVar::Unbound { id, level } = *slot {
                if level > current_level {
                    *slot = TyVar::Generic { id };
                }
            }
            Ty::Var(cell.clone())
        }
        Ty::Con(name, args) => Ty::Con(
            name,
            args.iter().map(|a| generalise(a, current_level)).collect(),
        ),
        Ty::Syn(name, args) => Ty::Syn(
            name,
            args.iter().map(|a| generalise(a, current_level)).collect(),
        ),
    }
}

// Deterministic Meta-to-Meta link: bind higher id to lower id.
fn bind_meta_pair(
    a: &Rc<RefCell<TyVar>>,
    id_a: u32,
    lvl_a: u32,
    b: &Rc<RefCell<TyVar>>,
    id_b: u32,
    lvl_b: u32,
) {
    if id_a == id_b {
        return;
    }
    let min_lvl = lvl_a.min(lvl_b);
    if id_a > id_b {
        if let Ok(mut slot) = b.try_borrow_mut() {
            *slot = TyVar::Unbound { id: id_b, level: min_lvl };
        }
        try_compress(a, Ty::Var(b.clone()));
    } else {
        if let Ok(mut slot) = a.try_borrow_mut() {
            *slot = TyVar::Unbound { id: id_a, level: min_lvl };
        }
        try_compress(b, Ty::Var(a.clone()));
    }
}
