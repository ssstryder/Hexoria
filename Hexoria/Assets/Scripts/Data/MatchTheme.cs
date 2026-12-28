using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Hexoria.Data
{
    /// <summary>Models and colours of the pieces players put on the board. Swap this asset to re-skin a match.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Match Theme", fileName = "MATCHTHEME_New")]
    public sealed class MatchTheme : ScriptableObject
    {
        [Serializable]
        public struct TeamColor
        {
            public string Name;
            [Tooltip("Used by the interface.")] public Color Color;
            [Tooltip("Used by the 3D pieces.")] public Material Material;
            [Tooltip("A house in this colour, shown beside the player's name.")] public Texture2D Picture;
        }

        [SerializeField] private TeamColor[] teams = Array.Empty<TeamColor>();

        [Header("Pieces")]
        [SerializeField] private GameObject road;
        [SerializeField] private GameObject settlement;
        [SerializeField] private GameObject city;
        [SerializeField] private GameObject raider;
        [SerializeField] private GameObject die;
        [SerializeField] private GameObject diceTray;

        [Header("Placement markers")]
        [SerializeField] private GameObject siteMarker;
        [SerializeField] private GameObject roadMarker;
        [SerializeField] private Material markerMaterial;
        [SerializeField] private Material markerHoverMaterial;

        [Header("Interface")]
        [SerializeField, FormerlySerializedAs("cardBack")] private Texture2D resourceBack;
        [SerializeField] private Texture2D developmentBack;
        [SerializeField] private Texture2D roadIcon;
        [SerializeField] private Texture2D settlementIcon;
        [SerializeField] private Texture2D cityIcon;

        public IReadOnlyList<TeamColor> Teams => teams;
        public GameObject Road => road;
        public GameObject Settlement => settlement;
        public GameObject City => city;
        public GameObject Raider => raider;
        public GameObject Die => die;
        public GameObject DiceTray => diceTray;
        public GameObject SiteMarker => siteMarker;
        public GameObject RoadMarker => roadMarker;
        public Texture2D ResourceBack => resourceBack;
        public Texture2D DevelopmentBack => developmentBack;
        public Texture2D RoadIcon => roadIcon;
        public Texture2D SettlementIcon => settlementIcon;
        public Texture2D CityIcon => cityIcon;
        public Material MarkerMaterial => markerMaterial;
        public Material MarkerHoverMaterial => markerHoverMaterial;
    }
}
