"""Convert the pinned upstream Real-ESRGAN checkpoint without executing pickle code.
Run with Python + onnx + numpy: convert_model.py model.pth src/general.onnx
"""
import hashlib
import sys
import zipfile
import pickletools
from pathlib import Path

import numpy as np
import onnx
from onnx import helper as h, numpy_helper as nh, TensorProto as T

path = Path(sys.argv[1])
if hashlib.sha256(path.read_bytes()).hexdigest() != "8dc7edb9ac80ccdc30c3a5dca6616509367f05fbc184ad95b731f05bece96292":
    raise ValueError("Use the original realesr-general-x4v3.pth from v0.2.5.0")
z = zipfile.ZipFile(path)
keys = [a for o,a,p in pickletools.genops(z.read("archive/data.pkl"))
        if o.name=="BINUNICODE" and a.endswith((".weight",".bias"))]
weights = []
nodes = []
name = "rgb"
for i,key in enumerate(keys):
    layer,kind = key.split(".")[1:]
    n = int(layer)
    out_channels = 48 if n == 66 else 64
    shape = (64,1,1) if n%2 else (out_channels,3 if not n else 64,3,3) if kind=="weight" else (out_channels,)
    data = np.frombuffer(z.read("archive/data/"+str(i)),dtype="<f4").reshape(shape)
    weights.append(nh.from_array(data,key))
    if n%2 or kind=="bias":
        inputs = [name,key] if n%2 else [name,keys[i-1],key]
        name = "l"+layer
        nodes.append(h.make_node("PRelu" if n%2 else "Conv",inputs,[name],**({} if n%2 else {"pads":[1,1,1,1]})))
assert len(keys)==101 and name=="l66"
weights.append(nh.from_array(np.array([1,1,4,4],dtype=np.float32),"scales"))
nodes.extend([
    h.make_node("DepthToSpace",[name],["detail"],blocksize=4,mode="CRD"),
    h.make_node("Resize",["rgb","","scales"],["base"],mode="nearest",coordinate_transformation_mode="asymmetric",nearest_mode="floor"),
    h.make_node("Add",["base","detail"],["up"])
])
graph=h.make_graph(nodes,"SRVGGNetCompact",[h.make_tensor_value_info("rgb",T.FLOAT,[1,3,"h","w"])],
                   [h.make_tensor_value_info("up",T.FLOAT,[1,3,"h4","w4"])],weights)
model=h.make_model(graph,opset_imports=[h.make_opsetid("",17)],ir_version=9)
onnx.checker.check_model(model)
onnx.save(model,sys.argv[2])
