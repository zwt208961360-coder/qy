import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
// 经典脚本(world/rig/game)通过全局 THREE 使用同一份 three; 这样 GLTFLoader 产出的对象能与渲染器兼容
window.THREE = THREE;
window.GLTFLoader = GLTFLoader;
