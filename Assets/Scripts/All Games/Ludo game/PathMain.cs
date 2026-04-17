using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PathMain : MonoBehaviour
{
    public PathPoint[] commonPath;
    public PathPoint[] bluePath;
    public PathPoint[] redPath;
    public PathPoint[] greenPath;
    public PathPoint[] yellowPath;
    public PathPoint[] BasePath;

    [Header("Scale and position")]
    public float[] scale;
    public float[] positionDiffrence;
}