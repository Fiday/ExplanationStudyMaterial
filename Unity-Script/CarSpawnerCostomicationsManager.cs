using System.Collections.Generic;
using UnityEngine;

namespace DefaultNamespace
{
    public class CarSpawnerCostomicationsManager : GlobalAccessible<CarSpawnerCostomicationsManager>
    {
        [SerializeField] public List<Texture2D> possibleColors;

    }
}