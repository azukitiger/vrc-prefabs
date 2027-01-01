---
title: "🔧 Find Property Animations"
sidebar_label: "Find Property Animations"
sidebar_position: 1
---


Finds every animation in the project that changes a property.

## Instructions {#instructions}
1. Right-click a property in the Inspector, like a PhysBone setting or a blendshape, and pick **Find Animations Using This Property**.
2. For fields that can't be right-clicked, like a PhysBone's Rotation, open the component's **⋮** menu and pick **Find Animations Using This Component**. It lists every animation that changes that component, or turns its game object on or off.
3. A window lists each animation that changes it, with the path and property it uses.

Animations are matched by the object's name and the property, not the full path, so animations recorded from any root are found.
